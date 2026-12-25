using System.Globalization;
using MediCareLocal.Domain.Schedules;
using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Schedules;

/// <summary>One line of a weekly pattern. Times are text, such as 18:00, because they are times in India and not moments.</summary>
internal sealed class SessionTemplateDocument
{
    public const string Collection = "sessionTemplates";

    public ObjectId Id { get; init; }

    public required ObjectId AffiliationId { get; init; }

    public required ObjectId ClinicId { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required int Weekday { get; init; }

    public required string StartTime { get; init; }

    public required string EndTime { get; init; }

    public required int SlotMinutes { get; init; }

    public required string ValidFrom { get; init; }

    public string? ValidTo { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

internal sealed class DayOffDocument
{
    public const string Collection = "daysOff";

    public ObjectId Id { get; init; }

    public required ObjectId AffiliationId { get; init; }

    public required ObjectId ClinicId { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required string Date { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

internal sealed class SessionDocument
{
    public const string Collection = "sessions";

    public ObjectId Id { get; init; }

    public required ObjectId AffiliationId { get; init; }

    public required ObjectId ClinicId { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required string ServiceDate { get; init; }

    public required DateTime StartAt { get; init; }

    public required DateTime EndAt { get; init; }

    public required SessionMode Mode { get; init; }

    public required int SlotMinutes { get; init; }

    /// <summary>For the mode TOKEN, which comes later.</summary>
    public int? TokenLimit { get; init; }

    public required bool FromPattern { get; init; }

    public required SessionStatus Status { get; init; }

    public CancelReason? CancelReason { get; init; }

    /// <summary>The same for all sessions that one change cancelled.</summary>
    public ObjectId? ChangeId { get; init; }

    /// <summary>Raised by every change of the status of a booking in this session.</summary>
    public int QueueVersion { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

internal enum SlotStatus
{
    Open,
    Held,
    Booked,
    Blocked,
}

internal sealed class SlotDocument
{
    public const string Collection = "slots";

    public ObjectId Id { get; init; }

    public required ObjectId SessionId { get; init; }

    public required ObjectId ClinicId { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required string ServiceDate { get; init; }

    public required DateTime StartAt { get; init; }

    public required DateTime EndAt { get; init; }

    public required SlotStatus Status { get; init; }

    public string? HoldTokenHash { get; init; }

    public DateTime? HoldExpiresAt { get; init; }

    public ObjectId? BookingId { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

/// <summary>Dates are stored as 2027-01-31, so they sort as text and never move with a time zone.</summary>
internal static class ScheduleText
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "HH:mm";

    public static string Of(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    public static string Of(TimeOnly time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);

    public static DateOnly ToDate(string text) => DateOnly.ParseExact(text, DateFormat, CultureInfo.InvariantCulture);

    public static TimeOnly ToTime(string text) => TimeOnly.ParseExact(text, TimeFormat, CultureInfo.InvariantCulture);
}
