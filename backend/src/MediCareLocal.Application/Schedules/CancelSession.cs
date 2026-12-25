using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Schedules;

/// <param name="AffectedBookings">How many patients would be asked for a new time.</param>
/// <param name="CanChange">False when the session is over or cancelled, or while a patient is waiting or is with the doctor.</param>
public sealed record SessionChangePreview(int AffectedBookings, bool CanChange);

/// <summary>Says what cancelling a session would do, and changes nothing.</summary>
public sealed class PreviewSessionChangeHandler(
    IUnitOfWork unitOfWork, IScheduleRepository schedules, IBookingRepository bookings, TimeProvider time)
{
    public Task<Result<SessionChangePreview>> HandleAsync(string sessionId, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync((_, cancel) => PreviewAsync(sessionId, cancel), cancellationToken);

    private async Task<Result<SessionChangePreview>> PreviewAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (await schedules.FindSessionAsync(sessionId, cancellationToken) is not { } session)
        {
            return ScheduleErrors.SessionNotFound;
        }

        if (!session.IsOpen || session.EndAt <= time.GetUtcNow().UtcDateTime)
        {
            return new SessionChangePreview(0, CanChange: false);
        }

        var open = await bookings.FindOpenOfSessionsAsync([session], cancellationToken);
        return new SessionChangePreview(open.Count, CanChange: !ScheduleChanges.HasPatientThere(open));
    }
}

/// <summary>
/// Cancels one session, also one that is going on, and asks its patients for a new time. To move a session, the doctor
/// adds the new one with <see cref="CreateSessionHandler"/>. The weekly pattern does not bring the session back.
/// A suspended doctor or clinic can still do it, because the patients must know that nobody is there.
/// </summary>
public sealed class CancelSessionHandler(
    IUnitOfWork unitOfWork, IScheduleRepository schedules, ScheduleChanges changes, TimeProvider time)
{
    public Task<Result> HandleAsync(string sessionId, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync((transaction, cancel) => CancelAsync(transaction, sessionId, cancel), cancellationToken);

    private async Task<Result> CancelAsync(ITransaction transaction, string sessionId, CancellationToken cancellationToken)
    {
        if (await schedules.FindSessionAsync(sessionId, cancellationToken) is not { } session)
        {
            return ScheduleErrors.SessionNotFound;
        }

        // The answer of the first request may have been lost.
        if (!session.IsOpen)
        {
            return Result.Success();
        }

        if (session.EndAt <= time.GetUtcNow().UtcDateTime)
        {
            return ScheduleErrors.SessionOver;
        }

        await schedules.LockAsync(session.Link.DoctorId, cancellationToken);
        return await changes.CancelWithBookingsAsync(transaction, [session], CancelReason.ByHand, cancellationToken);
    }
}
