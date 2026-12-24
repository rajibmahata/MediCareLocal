using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Creates the token that proves a login. The API checks it on every request.</summary>
public interface IAccessTokens
{
    /// <param name="userId">The patient or staff user.</param>
    /// <param name="role">Decides what the person may do.</param>
    /// <param name="scope">Staff only: whose data the person may reach.</param>
    AccessToken Issue(string userId, UserRole role, StaffScope? scope = null);
}

public sealed record AccessToken(string Token, DateTime ExpiresAt, UserRole Role);
