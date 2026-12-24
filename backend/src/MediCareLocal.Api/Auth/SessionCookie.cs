using MediCareLocal.Application.Auth;

namespace MediCareLocal.Api.Auth;

/// <summary>
/// The refresh token in the browser. No script can read it, no other site can send it, and it goes
/// only to the login addresses.
/// </summary>
internal static class SessionCookie
{
    public const string Name = "cm_refresh";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    /// <summary>Puts the refresh token in the cookie, and gives the rest for the body.</summary>
    public static SessionResponse Write(HttpResponse response, UserSession session)
    {
        var options = Options();
        options.Expires = session.RefreshExpiresAt;
        response.Cookies.Append(Name, session.RefreshToken, options);
        return SessionResponse.From(session.AccessToken);
    }

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options());

    private static CookieOptions Options() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth",
    };
}
