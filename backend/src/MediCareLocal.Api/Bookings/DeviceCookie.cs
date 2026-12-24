using MediCareLocal.Application.Bookings;

namespace MediCareLocal.Api.Bookings;

/// <summary>
/// A random value that tells devices apart, so that one device holds one slot. It ends with the hold, so it
/// cannot follow anybody. A person who deletes it can hold another slot, and then only the rate limit counts.
/// </summary>
internal static class DeviceCookie
{
    private const string Name = "cm_device";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, HeldSlot held) => response.Cookies.Append(Name, held.Device, new CookieOptions
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/slots",
        MaxAge = held.ExpiresAt - held.HeldAt,
    });
}
