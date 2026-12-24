using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Admin;

/// <param name="Email">Of the new admin, who gets the invitation.</param>
/// <param name="Permissions">Names of <see cref="AdminPermissions"/>.</param>
public sealed record CreateAdmin(string Email, IReadOnlyList<string> Permissions);

internal sealed class CreateAdminValidator : AbstractValidator<CreateAdmin>
{
    public CreateAdminValidator() => RuleFor(request => request.Email).MustBeEmail();
}

/// <summary>The root admin invites another admin (FR-ADM-2). A second invitation with the same permissions sends a new link.</summary>
public sealed class CreateAdminHandler(
    IUnitOfWork unitOfWork, IStaffUserRepository staff, RootAdmins roots, StaffInvitations invitations, InvitationLimit limit)
{
    private static readonly CreateAdminValidator Validator = new();

    public async Task<Result<StaffUser>> HandleAsync(CreateAdmin request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => CreateAsync(transaction, StaffEmail.Normalize(request.Email), request.Permissions, cancel),
            cancellationToken);
    }

    private async Task<Result<StaffUser>> CreateAsync(
        ITransaction transaction, string email, IReadOnlyList<string> permissions, CancellationToken cancellationToken)
    {
        if (!await roots.IsCallerActiveAsync(cancellationToken))
        {
            return RootAdmins.NotActive;
        }

        if (await limit.CountAsync(email, cancellationToken) is { } tooMany)
        {
            return tooMany;
        }

        var invited = await invitations.InviteAsync(
            transaction, email, UserRole.Admin, StaffScope.OfAdmin(AdminPermissions.InOrder(permissions)), cancellationToken);
        return invited.IsSuccess ? (await staff.FindAsync(invited.Value, cancellationToken))! : invited.Error;
    }
}
