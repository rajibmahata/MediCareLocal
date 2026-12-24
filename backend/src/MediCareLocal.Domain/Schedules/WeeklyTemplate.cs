namespace MediCareLocal.Domain.Schedules;

/// <summary>One line of a weekly pattern, such as every Monday from 18:00 to 21:00 in visits of 15 minutes.</summary>
/// <param name="Weekday">1 is Monday and 7 is Sunday.</param>
/// <param name="StartTime">In India.</param>
/// <param name="EndTime">In India, later on the same day.</param>
/// <param name="SlotMinutes">The length of one visit.</param>
/// <param name="ValidFrom">The first date that counts.</param>
/// <param name="ValidTo">The last date that counts, or nothing.</param>
public sealed record WeeklyTemplate(
    int Weekday, TimeOnly StartTime, TimeOnly EndTime, int SlotMinutes, DateOnly ValidFrom, DateOnly? ValidTo)
{
    private const int DaysInAWeek = 7;

    public bool IsOn(DateOnly date) =>
        WeekdayOf(date) == Weekday && date >= ValidFrom && (ValidTo is not { } last || date <= last);

    /// <summary>True when there is a date on which both take place at the same time.</summary>
    public bool Overlaps(WeeklyTemplate other)
    {
        if (Weekday != other.Weekday || StartTime >= other.EndTime || EndTime <= other.StartTime)
        {
            return false;
        }

        var from = ValidFrom > other.ValidFrom ? ValidFrom : other.ValidFrom;
        var first = from.AddDays((Weekday - WeekdayOf(from) + DaysInAWeek) % DaysInAWeek);
        return IsOn(first) && other.IsOn(first);
    }

    private static int WeekdayOf(DateOnly date) => date.DayOfWeek == DayOfWeek.Sunday ? DaysInAWeek : (int)date.DayOfWeek;
}
