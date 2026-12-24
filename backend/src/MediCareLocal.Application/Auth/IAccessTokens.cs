using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Creates the token that proves a login. The API checks it on every request.</summary>
public interface IAccessTokens
{
    AccessToken Issue(string userId, UserRole role);
}

public sealed record AccessToken(string Token, DateTime ExpiresAt, UserRole Role);
