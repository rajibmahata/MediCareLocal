using System.Security.Cryptography;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>
/// Removes the authenticator app of a person who has lost it. The old password, all sessions and all older
/// links end too. Otherwise somebody who knows the password could ask for the reset and set up an app of
/// their own. The person goes on with a link to the mailbox, or with one that an operator hands over.
/// </summary>
public sealed class StaffTotpReset(
    IStaffUserRepository staff,
    IStaffLinkRepository links,
    IRefreshTokenRepository refreshTokens,
    IPasswords passwords,
    TimeProvider time)
{
    public const string ResetEvent = "STAFF_TOTP_RESET";

    internal static readonly Error NotFound = new(ErrorCode.NotFound, "There is no such account.");

    private static readonly Error NothingToReset = new(
        ErrorCode.InvalidStateChange, "This account has no second factor, or it is suspended.");

    /// <summary>A password that nobody knows. Make it before the transaction, because it is slow on purpose.</summary>
    internal string NewUnknownPassword() => passwords.Hash(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

    /// <param name="transaction">Of the unit of work.</param>
    /// <param name="user">Who lost the app.</param>
    /// <param name="unknownPasswordHash">From <see cref="NewUnknownPassword"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <param name="mayRepeat">Also when the app is already gone, to get another link.</param>
    /// <returns>The link for the new password. It is not sent yet.</returns>
    internal async Task<Result<StaffLink>> ResetAsync(
        ITransaction transaction, StaffUser user, string unknownPasswordHash, CancellationToken cancellationToken, bool mayRepeat = false)
    {
        if (!user.ResetTotp(unknownPasswordHash, mayRepeat))
        {
            return NothingToReset;
        }

        await staff.SaveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry(ResetEvent, "staffUser", user.Id, "totpSecret", "totpConfirmedAt", "passwordHash"));
        await refreshTokens.EndAllAsync(UserType.Staff, user.Id, cancellationToken);

        await links.EndAllAsync(user.Id, cancellationToken);
        var link = StaffLink.ForPasswordReset(EntityId.New(), user.Id, time.GetUtcNow().UtcDateTime);
        await links.AddAsync(link, cancellationToken);
        return link;
    }
}
