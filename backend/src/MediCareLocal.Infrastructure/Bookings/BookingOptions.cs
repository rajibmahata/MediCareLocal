using MediCareLocal.Application.Bookings;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Bookings;

public sealed class BookingOptions
{
    public const string Section = "Booking";

    public int HoldMinutes { get; set; } = 5;

    public int MaxUpcomingBookings { get; set; } = 5;

    // The same limits as for the setting in openapi.yaml.
    internal bool HasGoodHoldTime() => HoldMinutes is >= 2 and <= 15;

    internal bool HasGoodBookingLimit() => MaxUpcomingBookings is >= 1 and <= 20;
}

internal sealed class BookingSettings(IOptions<BookingOptions> options) : IBookingSettings
{
    public TimeSpan HoldTime => TimeSpan.FromMinutes(options.Value.HoldMinutes);

    public int MaxUpcomingBookings => options.Value.MaxUpcomingBookings;
}
