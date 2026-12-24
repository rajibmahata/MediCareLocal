using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>The first half of every staff login: email, password, the lock and the status.</summary>
public sealed class StaffPasswordCheck(IStaffUserRepository staff, IPasswords passwords, TimeProvider time)
{
    /// <summary>
    /// The person, or nothing when the email is unknown, the password is wrong or the account is
    /// locked or suspended. A wrong password is counted, so the unit of work must succeed.
    /// </summary>
    public async Task<StaffUser?> FindAsync(
        ITransaction transaction, string email, string password, CancellationToken cancellationToken)
    {
        var user = await staff.FindByEmailAsync(StaffEmail.Normalize(email), cancellationToken);
        var isRight = passwords.Matches(password, user?.PasswordHash);
        if (user is null || user.IsSuspended || user.IsLocked(time.GetUtcNow().UtcDateTime))
        {
            return null;
        }

        if (!isRight)
        {
            await RefuseAsync(transaction, user, cancellationToken);
            return null;
        }

        // This write matters: many guesses at once then collide and are counted one by one.
        await staff.SaveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry("STAFF_PASSWORD_ACCEPTED", "staffUser", user.Id));
        return user;
    }

    /// <summary>Counts a wrong password or a wrong code.</summary>
    public async Task RefuseAsync(ITransaction transaction, StaffUser user, CancellationToken cancellationToken)
    {
        user.CountFailedLogin(time.GetUtcNow().UtcDateTime);
        await staff.SaveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry("STAFF_LOGIN_REFUSED", "staffUser", user.Id, "failedLogins", "lockedUntil"));
    }
}
