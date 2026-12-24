using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>The rules that keep the management of the admins in the right hands. Both take part in the transaction.</summary>
public sealed class RootAdmins(IStaffUserRepository staff, ICaller caller)
{
    internal static readonly Error LastRootAdmin = new(ErrorCode.LastRootAdmin, "Nobody else could manage the admins.");
    internal static readonly Error NotActive = new(ErrorCode.Forbidden, "The account of this root admin is not active.");

    /// <summary>
    /// Whether the account of the caller still works. An access token lives on for 15 minutes after its account
    /// was closed. Without this check, that is enough to open the account again or to invite a helper.
    /// </summary>
    internal async Task<bool> IsCallerActiveAsync(CancellationToken cancellationToken) =>
        caller.Actor.Id is { } id
        && await staff.FindAsync(id, cancellationToken) is { Role: UserRole.RootAdmin, MayHaveSession: true };

    /// <summary>Whether another root admin can log in when this one no longer can.</summary>
    internal async Task<bool> KeepAnotherAsync(StaffUser leaving, CancellationToken cancellationToken)
    {
        var others = (await staff.FindRootAdminsAsync(cancellationToken))
            .Where(root => root.Id != leaving.Id && root.MayHaveSession)
            .ToList();

        // Two root admins who close each other at the same time must collide, or nobody would be left.
        foreach (var other in others)
        {
            await staff.SaveAsync(other, cancellationToken);
        }

        return others.Count > 0;
    }
}
