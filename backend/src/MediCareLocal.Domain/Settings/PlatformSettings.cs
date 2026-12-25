namespace MediCareLocal.Domain.Settings;

/// <summary>What an admin can change while the platform runs. The values here count until somebody does.</summary>
public sealed record PlatformSettings
{
    public const int FewestHoldMinutes = 2;
    public const int MostHoldMinutes = 15;
    public const int MostHides = 10;
    public const int MostUpcomingBookings = 20;

    /// <summary>How long a slot is kept for one person (BR-5).</summary>
    public int HoldMinutes { get; init; } = 5;

    /// <summary>How many reviews a doctor can hide. Never more than 10.</summary>
    public int HideLimit { get; init; } = MostHides;

    /// <summary>How many bookings in the future a patient can have at the same time.</summary>
    public int MaxUpcomingBookings { get; init; } = 5;

    /// <summary>The languages that people can choose, in the order of <see cref="Locale"/>. English is always there.</summary>
    public IReadOnlyList<Locale> Locales { get; init; } = [Locale.En, Locale.Hi, Locale.Bn];
}
