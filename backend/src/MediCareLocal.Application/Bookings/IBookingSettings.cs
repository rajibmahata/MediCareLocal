namespace MediCareLocal.Application.Bookings;

/// <summary>The numbers of the booking rules. ADMIN-01 lets an admin change them.</summary>
public interface IBookingSettings
{
    /// <summary>How long a slot is kept for one person (BR-5).</summary>
    TimeSpan HoldTime { get; }

    /// <summary>How many confirmed bookings in the future one patient can have.</summary>
    int MaxUpcomingBookings { get; }
}
