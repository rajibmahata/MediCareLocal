namespace MediCareLocal.Api.RateLimiting;

/// <summary>The named limits. An endpoint picks one with <c>[EnableRateLimiting(RateLimitPolicies.Search)]</c>.</summary>
public static class RateLimitPolicies
{
    public const string Search = "search";
    public const string Otp = "otp";
    public const string Login = "login";
    public const string Hold = "hold";
    public const string Booking = "booking";
    public const string Support = "support";

    /// <summary>Everything that sends an invitation by email to an address that the caller types, such as the registration of a clinic.</summary>
    public const string Invitation = "invitation";

    /// <summary>Invitations by an admin, who adds many clinics of a new area at once.</summary>
    public const string AdminInvitation = "adminInvitation";

    /// <summary>Certificates. Each upload needs about 17 MB of memory, so all of them at once must fit in the API.</summary>
    public const string Upload = "upload";

    /// <summary>Corrections of a registration, whose answer says if a number is taken.</summary>
    public const string Correction = "correction";

    /// <summary>Changes of a schedule. One of them can create and block thousands of slots.</summary>
    public const string Schedule = "schedule";

    /// <summary>Resets of a lost authenticator app. Each one ends a password and all sessions of somebody.</summary>
    public const string Recovery = "recovery";

    /// <summary>
    /// Requests from one address. Mobile networks in India put many people behind one address, so
    /// these stop floods only. Limits for one phone or account belong to the use cases.
    /// Change one with a setting, such as <c>RateLimits:search:Requests</c>.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, RateLimit> Defaults = new Dictionary<string, RateLimit>
    {
        [Search] = new() { Requests = 120, Window = TimeSpan.FromMinutes(1) },
        [Otp] = new() { Requests = 30, Window = TimeSpan.FromMinutes(15) },
        [Login] = new() { Requests = 30, Window = TimeSpan.FromMinutes(15) },
        [Hold] = new() { Requests = 30, Window = TimeSpan.FromMinutes(1) },
        [Booking] = new() { Requests = 30, Window = TimeSpan.FromMinutes(1) },
        [Support] = new() { Requests = 10, Window = TimeSpan.FromMinutes(15) },
        [Invitation] = new() { Requests = 10, Window = TimeSpan.FromMinutes(15) },
        [Recovery] = new() { Requests = 20, Window = TimeSpan.FromMinutes(15) },
        [Correction] = new() { Requests = 10, Window = TimeSpan.FromMinutes(15) },
        [Upload] = new() { Requests = 20, Window = TimeSpan.FromMinutes(15) },
        [Schedule] = new() { Requests = 60, Window = TimeSpan.FromMinutes(15) },
        [AdminInvitation] = new() { Requests = 60, Window = TimeSpan.FromMinutes(15) },
    };
}

internal sealed class RateLimit
{
    public int Requests { get; set; }

    public TimeSpan Window { get; set; }
}
