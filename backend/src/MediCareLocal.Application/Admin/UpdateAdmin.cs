using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Admin;

/// <param name="AdminId">From the address of the request.</param>
/// <param name="Permissions">The whole new list. Empty to leave it as it is.</param>
/// <param name="Active">False closes the account, and true opens it again. Empty to leave it as it is.</param>
public sealed record UpdateAdmin(string AdminId, IReadOnlyList<string>? Permissions, bool? Active);

/// <summary>
/// The root admin changes the permissions of an admin, or closes and opens an account. There is always one
/// root admin left who can log in.
/// </summary>
public sealed class UpdateAdminHandler(IUnitOfWork unitOfWork, IStaffUserRepository staff, RootAdmins roots, StaffSuspension suspension)
{
    private static readonly Error NotFound = new(ErrorCode.NotFound, "This admin does not exist.");
    private static readonly Error NoList = new(ErrorCode.InvalidStateChange, "A root admin has every permission.");

    public Task<Result<StaffUser>> HandleAsync(UpdateAdmin request, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync((transaction, cancel) => UpdateAsync(transaction, request, cancel), cancellationToken);

    private async Task<Result<StaffUser>> UpdateAsync(
        ITransaction transaction, UpdateAdmin request, CancellationToken cancellationToken)
    {
        if (!await roots.IsCallerActiveAsync(cancellationToken))
        {
            return RootAdmins.NotActive;
        }

        if (await staff.FindAsync(request.AdminId, cancellationToken) is not { IsPlatformAdmin: true } admin)
        {
            return NotFound;
        }

        if (request.Permissions is not null)
        {
            var permissions = AdminPermissions.InOrder(request.Permissions);
            var isSame = admin.Scope.Permissions.ToHashSet().SetEquals(permissions);
            if (!admin.ChangePermissions(permissions))
            {
                return NoList;
            }

            if (!isSame)
            {
                await staff.SaveAsync(admin, cancellationToken);
                transaction.Audit(new AuditEntry("ADMIN_PERMISSIONS_CHANGED", "staffUser", admin.Id, "permissions"));
            }
        }

        if (request.Active == false && !admin.IsSuspended)
        {
            if (admin.Role == UserRole.RootAdmin && !await roots.KeepAnotherAsync(admin, cancellationToken))
            {
                return RootAdmins.LastRootAdmin;
            }

            await suspension.SuspendAsync(transaction, admin, cancellationToken);
        }
        else if (request.Active == true && admin.IsSuspended)
        {
            await suspension.RestoreAsync(transaction, admin, cancellationToken);
        }

        return admin;
    }
}
