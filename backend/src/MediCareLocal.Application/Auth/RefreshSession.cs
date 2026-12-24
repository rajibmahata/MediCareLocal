using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <param name="RefreshToken">From the cookie. Empty when there is none.</param>
public sealed record RefreshSession(string? RefreshToken);

/// <summary>
/// Gives a new access token and replaces the refresh token. Role, clinic and permissions are read
/// again, so a change counts from here on.
/// </summary>
public sealed class RefreshSessionHandler(
    IUnitOfWork unitOfWork,
    UserSessions sessions,
    IStaffUserRepository staff,
    IPatientRepository patients,
    IAccessTokens accessTokens,
    TimeProvider time)
{
    // One answer for no token, and for an unknown, old, used and ended one.
    private static readonly Error Refused = new(ErrorCode.Unauthenticated, "Log in again.");

    public async Task<Result<UserSession>> HandleAsync(RefreshSession request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            return Refused;
        }

        // Ending a family must be saved, so the work succeeds without a session and is refused here.
        var refreshed = await unitOfWork.RunAsync(
            async (transaction, cancel) => Result.Success(await RunAsync(transaction, request.RefreshToken, cancel)), cancellationToken);
        return refreshed.Value is { } session ? session : Refused;
    }

    private async Task<UserSession?> RunAsync(ITransaction transaction, string refreshToken, CancellationToken cancellationToken)
    {
        var token = await sessions.FindAsync(refreshToken, cancellationToken);
        if (token is null)
        {
            return null;
        }

        if (token.WasUsed)
        {
            await sessions.EndAsync(transaction, token, "SESSION_REUSE_DETECTED", cancellationToken);
            return null;
        }

        if (token.HasEnded(time.GetUtcNow().UtcDateTime))
        {
            return null;
        }

        if (await IssueAsync(token, cancellationToken) is not { } accessToken)
        {
            await sessions.EndAsync(transaction, token, "SESSION_ENDED", cancellationToken);
            return null;
        }

        var session = await sessions.ContinueAsync(token, accessToken, cancellationToken);
        UserSessions.Audit(transaction, "SESSION_REFRESHED", token.UserType, token.UserId);
        return session;
    }

    /// <summary>Nothing when this person may not log in any more.</summary>
    private async Task<AccessToken?> IssueAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        if (token.UserType == UserType.Patient)
        {
            return await patients.FindAsync(token.UserId, cancellationToken) is { Status: PatientStatus.Active } patient
                ? accessTokens.Issue(patient.Id, UserRole.Patient)
                : null;
        }

        return await staff.FindAsync(token.UserId, cancellationToken) is { MayHaveSession: true } user
            ? accessTokens.Issue(user.Id, user.Role, user.Scope)
            : null;
    }
}
