using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>
/// Closes and opens staff accounts. The use cases that suspend an admin, a clinic or a doctor call it
/// inside their own transaction. They check first that the caller may do this.
/// </summary>
public sealed class StaffSuspension(IStaffUserRepository staff, UserSessions sessions)
{
    /// <summary>Refuses every new login and ends all sessions. The last access token ends 15 minutes later at most.</summary>
    public async Task SuspendAsync(ITransaction transaction, StaffUser user, CancellationToken cancellationToken)
    {
        user.Suspend();
        await SaveAsync(transaction, user, "STAFF_SUSPENDED", cancellationToken);
        await sessions.EndAllAsync(transaction, UserType.Staff, user.Id, cancellationToken);
    }

    /// <summary>The person can log in again, with the same password and second factor.</summary>
    public Task RestoreAsync(ITransaction transaction, StaffUser user, CancellationToken cancellationToken)
    {
        user.Restore();
        return SaveAsync(transaction, user, "STAFF_RESTORED", cancellationToken);
    }

    private async Task SaveAsync(ITransaction transaction, StaffUser user, string action, CancellationToken cancellationToken)
    {
        await staff.SaveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry(action, "staffUser", user.Id, "status"));
    }
}
