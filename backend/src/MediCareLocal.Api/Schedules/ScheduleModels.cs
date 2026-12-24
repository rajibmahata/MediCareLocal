using System.Globalization;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Schedules;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Api.Schedules;

/// <summary>The numbers and the first date are needed. Without that, a missing one would be read as 0.</summary>
public sealed record SessionTemplateModel(
    [property: JsonRequired] int Weekday,
    string StartTime,
    string EndTime,
    [property: JsonRequired] int SlotMinutes,
    [property: JsonRequired] DateOnly ValidFrom,
    DateOnly? ValidTo = null)
{
    internal TemplateInput ToInput() => new(Weekday, StartTime, EndTime, SlotMinutes, ValidFrom, ValidTo);

    internal static SessionTemplateModel From(WeeklyTemplate template) => new(
        template.Weekday, ToText(template.StartTime), ToText(template.EndTime), template.SlotMinutes, template.ValidFrom, template.ValidTo);

    private static string ToText(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}

public sealed record CreateSessionRequest(
    string AffiliationId,
    [property: JsonRequired] DateTimeOffset StartAt,
    [property: JsonRequired] DateTimeOffset EndAt,
    [property: JsonRequired][property: JsonConverter(typeof(UpperSnakeCaseEnum<SessionMode>))] SessionMode Mode,
    int? SlotMinutes = null,
    int? TokenLimit = null)
{
    internal CreateSession ToCommand() => new(AffiliationId, StartAt.UtcDateTime, EndAt.UtcDateTime, Mode, SlotMinutes);
}

public sealed record VisitSessionResponse(
    string Id,
    string AffiliationId,
    string ClinicId,
    string DoctorId,
    DateOnly ServiceDate,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<SessionMode>))] SessionMode Mode,
    int? SlotMinutes,
    int? TokenLimit,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<SessionStatus>))] SessionStatus Status,
    int BookedCount)
{
    internal static VisitSessionResponse From(PlannedSession planned) => From(planned.Session, planned.BookedCount);

    internal static VisitSessionResponse From(VisitSession session, int bookedCount) => new(
        session.Id,
        session.Link.AffiliationId,
        session.Link.ClinicId,
        session.Link.DoctorId,
        session.ServiceDate,
        session.StartAt,
        session.EndAt,
        session.Mode,
        session.SlotMinutes,
        TokenLimit: null,
        session.Status,
        bookedCount);
}
