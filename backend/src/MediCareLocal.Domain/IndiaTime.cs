namespace MediCareLocal.Domain;

/// <summary>
/// The clock in India. It is always 5 hours and 30 minutes ahead of UTC, so nothing depends on the time
/// zones that are installed on the server.
/// </summary>
public static class IndiaTime
{
    private static readonly TimeSpan Offset = new(5, 30, 0);

    /// <summary>The date in India at this moment. 18:30 UTC is already the next day.</summary>
    public static DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(utc + Offset);

    /// <summary>What a clock in India shows at this moment.</summary>
    public static TimeOnly TimeOf(DateTime utc) => TimeOnly.FromDateTime(utc + Offset);

    /// <summary>Midnight in India at the start of this date, in UTC.</summary>
    public static DateTime StartOf(DateOnly date) => ToUtc(date, TimeOnly.MinValue);

    /// <summary>The moment, in UTC, when a clock in India shows this date and time.</summary>
    public static DateTime ToUtc(DateOnly date, TimeOnly time) => DateTime.SpecifyKind(date.ToDateTime(time) - Offset, DateTimeKind.Utc);
}
