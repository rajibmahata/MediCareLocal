using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Schedules;

/// <summary>
/// Adds or removes a day off of a doctor at one clinic. A day off cancels every session there on that date,
/// also one that is going on, because a doctor can fall ill during it. Their patients are asked for a new time.
/// Removing it brings back the sessions of the weekly pattern, and not those that were added for one date.
/// </summary>
public sealed class SetDayOffHandler(
    IUnitOfWork unitOfWork, IScheduleRepository schedules, ScheduleChanges changes, TimeProvider time)
{
    public async Task<Result> HandleAsync(string affiliationId, DateOnly date, bool isOff, CancellationToken cancellationToken) =>
        time.CanPlanOn(date)
            ? await unitOfWork.RunAsync((transaction, cancel) => SetAsync(transaction, affiliationId, date, isOff, cancel), cancellationToken)
            : ScheduleErrors.Invalid("date", ScheduleRules.DateRange);

    private async Task<Result> SetAsync(
        ITransaction transaction, string affiliationId, DateOnly date, bool isOff, CancellationToken cancellationToken)
    {
        var found = await changes.FindLinkAsync(affiliationId, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var link = found.Value;
        var schedule = await schedules.FindScheduleAsync(link.DoctorId, cancellationToken);
        var pattern = schedule.PatternOf(link);
        if (pattern.DaysOff.Contains(date) == isOff)
        {
            return Result.Success();
        }

        // After the read is early enough: all reads see one moment, and a change since then makes the lock collide.
        await schedules.LockAsync(link.DoctorId, cancellationToken);
        var days = pattern.DaysOff.Where(day => day != date);
        var replanned = await changes.ReplanAsync(
            transaction,
            schedule,
            pattern with { DaysOff = (isOff ? days.Append(date) : days).ToHashSet() },
            isOff ? [.. schedule.Remaining(link).Where(session => session.ServiceDate == date)] : [],
            CancelReason.DayOff,
            cancellationToken);
        if (!replanned.IsSuccess)
        {
            return replanned.Error;
        }

        await (isOff
            ? schedules.AddDayOffAsync(link, date, cancellationToken)
            : schedules.RemoveDaysOffAsync(link, date, cancellationToken));
        transaction.Audit(new AuditEntry(isOff ? "DAY_OFF_ADDED" : "DAY_OFF_REMOVED", "affiliation", link.AffiliationId, "daysOff"));
        return Result.Success();
    }
}
