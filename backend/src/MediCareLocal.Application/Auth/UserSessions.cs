using System.Buffers.Text;
using System.Security.Cryptography;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Starts, continues and ends sessions, inside the transaction of a use case.</summary>
public sealed class UserSessions(IRefreshTokenRepository refreshTokens, ISecrets secrets, IAccessTokens accessTokens, TimeProvider time)
{
    private const string HashPurpose = "session.refresh";
    private const int TokenBytes = 32;

    public Task<UserSession> StartForPatientAsync(string patientId, CancellationToken cancellationToken) =>
        AddTokenAsync(EntityId.New(), UserType.Patient, patientId, accessTokens.Issue(patientId, UserRole.Patient), cancellationToken);

    public Task<UserSession> StartForStaffAsync(StaffUser user, CancellationToken cancellationToken) =>
        AddTokenAsync(EntityId.New(), UserType.Staff, user.Id, accessTokens.Issue(user.Id, user.Role, user.Scope), cancellationToken);

    /// <param name="used">The token that this one replaces.</param>
    /// <param name="accessToken">Made from what the person may do now, and not at the login.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal async Task<UserSession> ContinueAsync(RefreshToken used, AccessToken accessToken, CancellationToken cancellationToken)
    {
        await refreshTokens.MarkUsedAsync(used.Id, cancellationToken);
        return await AddTokenAsync(used.FamilyId, used.UserType, used.UserId, accessToken, cancellationToken);
    }

    internal Task<RefreshToken?> FindAsync(string refreshToken, CancellationToken cancellationToken) =>
        refreshTokens.FindByHashAsync(secrets.Hash(HashPurpose, refreshToken), cancellationToken);

    /// <summary>Ends the session of this token.</summary>
    internal async Task EndAsync(ITransaction transaction, RefreshToken token, string action, CancellationToken cancellationToken)
    {
        if (await refreshTokens.EndFamilyAsync(token.FamilyId, cancellationToken))
        {
            Audit(transaction, action, token.UserType, token.UserId);
        }
    }

    /// <summary>
    /// Ends every session of this person. An access token that was given before still works until it
    /// ends, 15 minutes at most.
    /// </summary>
    public async Task EndAllAsync(ITransaction transaction, UserType userType, string userId, CancellationToken cancellationToken)
    {
        if (await refreshTokens.EndAllAsync(userType, userId, cancellationToken))
        {
            Audit(transaction, "ALL_SESSIONS_ENDED", userType, userId);
        }
    }

    // The person and not the token, because the tokens are deleted after a week and the audit log is not.
    internal static void Audit(ITransaction transaction, string action, UserType userType, string userId) =>
        transaction.Audit(new AuditEntry(action, userType == UserType.Patient ? "patient" : "staffUser", userId));

    private async Task<UserSession> AddTokenAsync(
        string familyId, UserType userType, string userId, AccessToken accessToken, CancellationToken cancellationToken)
    {
        var secret = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        var token = RefreshToken.Create(
            EntityId.New(), familyId, userType, userId, secrets.Hash(HashPurpose, secret), time.GetUtcNow().UtcDateTime);
        await refreshTokens.AddAsync(token, cancellationToken);
        return new UserSession(accessToken, secret, token.ExpiresAt);
    }
}
