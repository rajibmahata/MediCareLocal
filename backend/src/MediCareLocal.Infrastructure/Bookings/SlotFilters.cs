using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Bookings;

internal static class SlotFilters
{
    /// <summary>
    /// Free to take at this moment: open, or held by somebody whose time is over. Searches and calendars must
    /// use this too, and not only the status.
    /// </summary>
    public static FilterDefinition<SlotDocument> FreeAt(DateTime now)
    {
        var filter = Builders<SlotDocument>.Filter;
        return filter.Gt(slot => slot.StartAt, now)
            & (filter.Eq(slot => slot.Status, SlotStatus.Open) | ExpiredAt(now));
    }

    public static FilterDefinition<SlotDocument> ExpiredAt(DateTime now)
    {
        var filter = Builders<SlotDocument>.Filter;
        return filter.Eq(slot => slot.Status, SlotStatus.Held) & filter.Lte(slot => slot.HoldExpiresAt, now);
    }
}
