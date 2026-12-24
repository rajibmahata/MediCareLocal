using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Schedules;

/// <summary>What the changes of a schedule have in common. Every method takes part in the unit of work of the caller.</summary>
public sealed class ScheduleChanges(IScheduleRepository schedules)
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
    /// session that ends has bookings, or when the doctor is somewhere else at one of the new times.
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

        if ((await schedules.FindBookedAsync([.. ending.Select(session => session.Id)], cancellationToken)).Count > 0)
        {
            return ScheduleErrors.InUse;
        }

        await CancelAsync(transaction, ending, reason, cancellationToken);
        await CreateAsync(transaction, pattern.Link, next.ToCreate(pattern.Link), cancellationToken);
        return Result.Success();
    }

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

    private async Task CancelAsync(
        ITransaction transaction, IReadOnlyList<VisitSession> sessions, CancelReason reason, CancellationToken cancellationToken)
    {
        if (sessions.Count == 0)
        {
            return;
        }

        await schedules.CancelAsync([.. sessions.Select(session => session.Id)], reason, cancellationToken);
        foreach (var session in sessions)
        {
            transaction.Audit(new AuditEntry("SESSION_CANCELLED", "session", session.Id, "status"));
        }
    }
}
