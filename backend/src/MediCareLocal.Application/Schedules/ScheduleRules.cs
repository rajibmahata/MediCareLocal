using MediCareLocal.Domain;

namespace MediCareLocal.Application.Schedules;

internal static class ScheduleRules
{
    public const int ShortestSlot = 5;
    public const int LongestSlot = 120;
    public const int MostDaysAhead = 365;

    /// <summary>Of one doctor at one clinic. More than this is a mistake, and every change of a schedule reads them all.</summary>
    public const int MostSessionsADay = 10;

    public static readonly string SlotLength = $"{ShortestSlot} to {LongestSlot} minutes.";
    public static readonly string DateRange = $"From today up to {MostDaysAhead} days ahead.";

    public static bool IsSlotLength(int minutes) => minutes is >= ShortestSlot and <= LongestSlot;

    public static DateOnly Today(this TimeProvider time) => IndiaTime.DateOf(time.GetUtcNow().UtcDateTime);

    public static bool CanPlanOn(this TimeProvider time, DateOnly date) =>
        date >= time.Today() && date <= time.Today().AddDays(MostDaysAhead);
}
