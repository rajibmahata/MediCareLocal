using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Auth;

/// <summary>
/// The same limit as for a password reset, so that a clinic cannot fill the mailbox of another person.
/// Needs a unit of work. A message only counts when the unit of work is saved.
/// </summary>
public sealed class InvitationLimit(IOtpRepository sendLimits, ISecrets secrets, TimeProvider time)
{
    /// <param name="email">As <see cref="StaffEmail.Normalize"/> writes it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>RATE_LIMITED when this person got too many messages, and otherwise nothing.</returns>
    public async Task<Error?> CountAsync(string email, CancellationToken cancellationToken)
    {
        var limit = await sendLimits.GetSendLimitAsync(secrets.Hash(StaffSecrets.InvitedEmail, email), cancellationToken);
        if (!limit.TrySend(time.GetUtcNow().UtcDateTime, out var wait))
        {
            return new Error(ErrorCode.RateLimited, "Too many invitations for this email.") { RetryAfter = wait };
        }

        await sendLimits.SaveSendLimitAsync(limit, cancellationToken);
        return null;
    }
}
