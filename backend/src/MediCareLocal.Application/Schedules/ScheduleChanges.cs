using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Schedules;

/// <summary>What the changes of a schedule have in common. Every method takes part in the unit of work of the caller.</summary>
public sealed class ScheduleChanges(IScheduleRepository schedules, IBookingRepository bookings, TimeProvider time)
{
    /// <summary>A link of the caller that can have a schedule.</summary>
    internal async Task<Result<ScheduleLink>> FindLinkAsync(string affiliationId, CancellationToken cancellationToken) =>
        await schedules.FindLinkAsync(affiliationId, cancellationToken) switch
        {
            null => ScheduleErrors.LinkNotFound,
            { CanPlan: false } => ScheduleErrors.CannotPlan,
            var found => found.Link,
        };

    /// <summary>
    /// Gives a clinic another pattern: cancels the sessions that end, and creates the new ones. Refused when a
    /// patient of a session that ends is there already, or when the doctor is somewhere else at one of the new times.
    /// </summary>
    /// <param name="transaction">Of the caller.</param>
    /// <param name="schedule">As it is now.</param>
    /// <param name="pattern">The new one.</param>
    /// <param name="ending">The sessions that end.</param>
    /// <param name="reason">Why they end.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal async Task<Result> ReplanAsync(
        ITransaction transaction,
        DoctorSchedule schedule,
        WeeklyPattern pattern,
        IReadOnlyList<VisitSession> ending,
        CancelReason reason,
        CancellationToken cancellationToken)
    {
        var next = schedule.With(pattern).Without(ending, reason);
        if (next.Conflicts(pattern))
        {
            return ScheduleErrors.Overlap;
        }

        var cancelled = await CancelWithBookingsAsync(transaction, ending, reason, cancellationToken);
        if (!cancelled.IsSuccess)
        {
            return cancelled;
        }

        await CreateAsync(transaction, pattern.Link, next.ToCreate(pattern.Link), cancellationToken);
        return Result.Success();
    }

    /// <summary>
    /// Cancels open sessions of one doctor at one clinic, and asks the patients with a booking to pick a new time. The
    /// caller has called <see cref="IScheduleRepository.LockAsync"/>. Refused while a patient is waiting or is with the
    /// doctor, because the clinic must close that visit first.
    /// </summary>
    internal async Task<Result> CancelWithBookingsAsync(
        ITransaction transaction, IReadOnlyList<VisitSession> sessions, CancelReason reason, CancellationToken cancellationToken)
    {
        var open = await bookings.FindOpenOfSessionsAsync(sessions, cancellationToken);
        if (HasPatientThere(open))
        {
            return ScheduleErrors.InUse;
        }

        var now = time.GetUtcNow().UtcDateTime;
        foreach (var booking in open)
        {
            // All reads of a transaction see one moment, and a change since then makes it run again.
            if (!booking.AskForNewTime(now) || !await bookings.SaveStatusAsync(booking, cancellationToken))
            {
                throw new InvalidOperationException("The booking has changed inside of its own transaction.");
            }

            transaction.Audit(new AuditEntry("BOOKING_NEEDS_RESCHEDULE", "booking", booking.Id, "status"));
            transaction.Publish(BookingEvents.ScheduleChanged(booking.Id));
        }

        var changeId = await CancelAsync(transaction, sessions, reason, cancellationToken);
        if (open.Count > 0)
        {
            transaction.Publish(BookingEvents.ScheduleChangeSummary(changeId));
        }

        return Result.Success();
    }

    /// <summary>These bookings block a change of their session.</summary>
    internal static bool HasPatientThere(IEnumerable<Booking> open) => open.Any(booking => booking.Status != BookingStatus.Confirmed);

    internal async Task CreateAsync(
        ITransaction transaction, ScheduleLink link, IReadOnlyList<VisitSession> sessions, CancellationToken cancellationToken)
    {
        if (sessions.Count > 0)
        {
            await schedules.AddSessionsAsync(sessions, cancellationToken);
            transaction.Audit(new AuditEntry("SESSIONS_CREATED", "affiliation", link.AffiliationId, "sessions"));
        }
    }

    /// <summary>
    /// The doctor left the clinic, so another clinic can have the time. Sessions with bookings stay until BOOK-07
    /// flags those bookings.
    /// </summary>
    internal async Task EndAsync(ITransaction transaction, ScheduleLink link, CancellationToken cancellationToken)
    {
        await schedules.LockAsync(link.DoctorId, cancellationToken);
        var schedule = await schedules.FindScheduleAsync(link.DoctorId, cancellationToken);
        await schedules.ReplaceTemplatesAsync(link, [], cancellationToken);
        await schedules.RemoveDaysOffAsync(link, date: null, cancellationToken);
        if (schedule.PatternOf(link) is { Templates.Count: > 0 } or { DaysOff.Count: > 0 })
        {
            transaction.Audit(new AuditEntry("SCHEDULE_ENDED", "affiliation", link.AffiliationId, "templates", "daysOff"));
        }

        var remaining = schedule.Remaining(link).ToList();
        var booked = await schedules.FindBookedAsync([.. remaining.Select(session => session.Id)], cancellationToken);
        await CancelAsync(
            transaction, [.. remaining.Where(session => !booked.Contains(session.Id))], CancelReason.LinkEnded, cancellationToken);
    }

    /// <returns>The id that the sessions have in common from now on.</returns>
    private async Task<string> CancelAsync(
        ITransaction transaction, IReadOnlyList<VisitSession> sessions, CancelReason reason, CancellationToken cancellationToken)
    {
        var changeId = EntityId.New();
        if (sessions.Count == 0)
        {
            return changeId;
        }

        await schedules.CancelAsync([.. sessions.Select(session => session.Id)], reason, changeId, cancellationToken);
        foreach (var session in sessions)
        {
            transaction.Audit(new AuditEntry("SESSION_CANCELLED", "session", session.Id, "status"));
        }

        return changeId;
    }
}
