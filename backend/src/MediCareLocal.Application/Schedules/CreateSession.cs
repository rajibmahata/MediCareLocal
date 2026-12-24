using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Schedules;

public sealed record CreateSession(string AffiliationId, DateTime StartAt, DateTime EndAt, SessionMode Mode, int? SlotMinutes);

/// <summary>Adds a session for one date, also on a day off. It never changes the weekly pattern.</summary>
public sealed class CreateSessionHandler(
    IUnitOfWork unitOfWork, IScheduleRepository schedules, ScheduleChanges changes, TimeProvider time)
{
    public async Task<Result<VisitSession>> HandleAsync(CreateSession request, CancellationToken cancellationToken)
    {
        if (Check(request) is var (field, problem))
        {
            return ScheduleErrors.Invalid(field, problem);
        }

        return await unitOfWork.RunAsync((transaction, cancel) => CreateAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<VisitSession>> CreateAsync(
        ITransaction transaction, CreateSession request, CancellationToken cancellationToken)
    {
        var found = await changes.FindLinkAsync(request.AffiliationId, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var link = found.Value;
        await schedules.LockAsync(link.DoctorId, cancellationToken);
        var session = new VisitSession(
            EntityId.New(),
            link,
            IndiaTime.DateOf(request.StartAt),
            request.StartAt,
            request.EndAt,
            request.SlotMinutes!.Value,
            FromPattern: false);
        var schedule = await schedules.FindScheduleAsync(link.DoctorId, cancellationToken);
        if (schedule.IsBusyDuring(session))
        {
            return ScheduleErrors.Overlap;
        }

        if (schedule.Upcoming.Count(other => other.Link == link && other.ServiceDate == session.ServiceDate) >= ScheduleRules.MostSessionsADay)
        {
            return ScheduleErrors.TooMany;
        }

        await schedules.AddSessionsAsync([session], cancellationToken);
        transaction.Audit(new AuditEntry("SESSION_CREATED", "session", session.Id, "startAt", "endAt", "mode", "slotMinutes", "status"));
        return session;
    }

    private (string Field, string Problem)? Check(CreateSession request)
    {
        // Decision D-01: a queue with tokens comes later. The field is there already, so nothing has to be converted.
        if (request.Mode != SessionMode.Slot)
        {
            return ("mode", "Only SLOT for now.");
        }

        if (request.SlotMinutes is not { } minutes || !ScheduleRules.IsSlotLength(minutes))
        {
            return ("slotMinutes", ScheduleRules.SlotLength);
        }

        // The moments are limited first, because the last hours of the year 9999 have no date in India.
        var now = time.GetUtcNow().UtcDateTime;
        if (request.StartAt <= now
            || request.StartAt > now.AddDays(ScheduleRules.MostDaysAhead + 1)
            || !IsWholeMinute(request.StartAt)
            || !time.CanPlanOn(IndiaTime.DateOf(request.StartAt)))
        {
            return ("startAt", $"A whole minute in the future, up to {ScheduleRules.MostDaysAhead} days ahead.");
        }

        return request.EndAt - request.StartAt < TimeSpan.FromMinutes(minutes)
            || request.EndAt - request.StartAt > TimeSpan.FromDays(1)
            || !IsWholeMinute(request.EndAt)
            || IndiaTime.DateOf(request.EndAt) != IndiaTime.DateOf(request.StartAt)
                ? ("endAt", "A whole minute, later on the same day in India, with room for one visit.")
                : null;
    }

    private static bool IsWholeMinute(DateTime at) => at.Ticks % TimeSpan.TicksPerMinute == 0;
}
