namespace MediCareLocal.Application.Auth;

/// <summary>What a login gives. A class and not a record, because a record prints its values.</summary>
public sealed class UserSession(AccessToken accessToken, string refreshToken, DateTime refreshExpiresAt)
{
    public AccessToken AccessToken { get; } = accessToken;

    /// <summary>Goes into an HttpOnly cookie, and never into the body of an answer.</summary>
    public string RefreshToken { get; } = refreshToken;

    public DateTime RefreshExpiresAt { get; } = refreshExpiresAt;
}
