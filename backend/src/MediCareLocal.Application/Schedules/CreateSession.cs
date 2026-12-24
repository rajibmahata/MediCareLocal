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
        if ((await schedules.FindScheduleAsync(link.DoctorId, cancellationToken)).IsBusyDuring(session))
        {
            return ScheduleErrors.Overlap;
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

        if (request.StartAt <= time.GetUtcNow().UtcDateTime || !IsWholeMinute(request.StartAt) || !time.CanPlanOn(IndiaTime.DateOf(request.StartAt)))
        {
            return ("startAt", $"A whole minute in the future, up to {ScheduleRules.MostDaysAhead} days ahead.");
        }

        return request.EndAt - request.StartAt < TimeSpan.FromMinutes(minutes)
            || !IsWholeMinute(request.EndAt)
            || IndiaTime.DateOf(request.EndAt) != IndiaTime.DateOf(request.StartAt)
                ? ("endAt", "A whole minute, later on the same day in India, with room for one visit.")
                : null;
    }

    private static bool IsWholeMinute(DateTime at) => at.Ticks % TimeSpan.TicksPerMinute == 0;
}
