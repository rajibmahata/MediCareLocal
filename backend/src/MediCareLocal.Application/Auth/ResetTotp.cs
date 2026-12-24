using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <param name="Email">Of a doctor or somebody at a clinic, who has no other way to say who they are.</param>
public sealed record ResetStaffTotp(string Email);

internal sealed class ResetStaffTotpValidator : AbstractValidator<ResetStaffTotp>
{
    public ResetStaffTotpValidator() => RuleFor(request => request.Email).MustBeEmail();
}

/// <summary>
/// An admin helps a person who has lost the authenticator app. The accounts of admins are for the root admin
/// only, or an admin for support could take part in more than their permissions.
/// </summary>
public sealed class ResetTotpHandler(IUnitOfWork unitOfWork, IStaffUserRepository staff, RootAdmins roots, StaffTotpReset reset)
{
    private static readonly ResetStaffTotpValidator Validator = new();

    /// <summary>For doctors and the staff of clinics. An admin is not found.</summary>
    public async Task<Result> HandleAsync(ResetStaffTotp request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        var email = StaffEmail.Normalize(request.Email);
        return await RunAsync(cancel => staff.FindByEmailAsync(email, cancel), ofAdmins: false, cancellationToken);
    }

    /// <summary>For admins. Everybody else is not found.</summary>
    public Task<Result> HandleAdminAsync(string adminId, CancellationToken cancellationToken) =>
        RunAsync(cancel => staff.FindAsync(adminId, cancel), ofAdmins: true, cancellationToken);

    private Task<Result> RunAsync(
        Func<CancellationToken, Task<StaffUser?>> find, bool ofAdmins, CancellationToken cancellationToken)
    {
        var password = reset.NewUnknownPassword();
        return unitOfWork.RunAsync(
            async (transaction, cancel) =>
            {
                if (ofAdmins && !await roots.IsCallerActiveAsync(cancel))
                {
                    return RootAdmins.NotActive;
                }

                if (await find(cancel) is not { } user || user.IsPlatformAdmin != ofAdmins)
                {
                    return StaffTotpReset.NotFound;
                }

                // The way back goes through the mailbox. If that fails, only another root admin can help in the app.
                if (user.Role == UserRole.RootAdmin && !await roots.KeepAnotherAsync(user, cancel))
                {
                    return RootAdmins.LastRootAdmin;
                }

                var link = await reset.ResetAsync(transaction, user, password, cancel);
                if (!link.IsSuccess)
                {
                    return link.Error;
                }

                transaction.Publish(new OutboxEvent(StaffTotpReset.ResetEvent, (StaffInvitations.LinkId, link.Value.Id)));
                return Result.Success();
            },
            cancellationToken);
    }
}

/// <summary>
/// For the command on the server, when the only root admin has lost the authenticator app. It returns the
/// link and sends nothing, as <see cref="CreateRootAdminHandler"/> does. It can run again when that link was lost.
/// </summary>
public sealed class ResetRootAdminTotpHandler(
    IUnitOfWork unitOfWork, IStaffUserRepository staff, StaffTotpReset reset, StaffLinkToken linkToken)
{
    public Task<Result<RootAdminLink>> HandleAsync(string email, CancellationToken cancellationToken)
    {
        var password = reset.NewUnknownPassword();
        return unitOfWork.RunAsync<Result<RootAdminLink>>(
            async (transaction, cancel) =>
            {
                if (await staff.FindByEmailAsync(StaffEmail.Normalize(email), cancel) is not { Role: UserRole.RootAdmin } root)
                {
                    return StaffTotpReset.NotFound;
                }

                var link = await reset.ResetAsync(transaction, root, password, cancel, mayRepeat: true);
                if (!link.IsSuccess)
                {
                    return link.Error;
                }

                return new RootAdminLink(linkToken.AddressOf(link.Value.Id), link.Value.ExpiresAt);
            },
            cancellationToken);
    }
}
