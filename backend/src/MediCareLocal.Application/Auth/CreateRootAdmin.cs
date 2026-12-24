using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

public sealed record CreateRootAdmin(string Email);

/// <summary>A class and not a record, because a record prints its values.</summary>
public sealed class RootAdminLink(string address, DateTime expiresAt)
{
    /// <summary>Opens the page where the root admin sets a password. Whoever has it owns the platform.</summary>
    public string Address { get; } = address;

    public DateTime ExpiresAt { get; } = expiresAt;
}

internal sealed class CreateRootAdminValidator : AbstractValidator<CreateRootAdmin>
{
    public CreateRootAdminValidator() => RuleFor(request => request.Email).MustBeEmail();
}

/// <summary>
/// Creates the first root admin, for the command on the server (FR-ADM-1). It returns the link and
/// sends nothing, because the first installation may not have an email provider yet. Until the
/// link is used, the command can run again: it gives a new link, and corrects the email.
/// </summary>
public sealed class CreateRootAdminHandler(
    IUnitOfWork unitOfWork, IStaffUserRepository staff, StaffInvitations invitations, StaffLinkToken linkToken)
{
    private static readonly CreateRootAdminValidator Validator = new();
    private static readonly Error AlreadyThere = new(ErrorCode.InvalidStateChange, "There is a root admin already.");
    private static readonly Error EmailInUse = new(ErrorCode.InUse, "This email already belongs to a staff account.");

    public async Task<Result<RootAdminLink>> HandleAsync(CreateRootAdmin request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => CreateAsync(transaction, StaffEmail.Normalize(request.Email), cancel), cancellationToken);
    }

    private async Task<Result<RootAdminLink>> CreateAsync(
        ITransaction transaction, string email, CancellationToken cancellationToken)
    {
        var root = await staff.FindRootAdminAsync(cancellationToken);
        if (root?.PasswordHash is not null)
        {
            return AlreadyThere;
        }

        if (await staff.FindByEmailAsync(email, cancellationToken) is { } owner && owner.Id != root?.Id)
        {
            return EmailInUse;
        }

        if (root is null)
        {
            root = StaffUser.Invite(EntityId.New(), email, UserRole.RootAdmin, StaffScope.Platform);
            await invitations.AddAsync(transaction, root, cancellationToken);
        }
        else if (root.Email != email)
        {
            root.CorrectEmail(email);
            await staff.SaveAsync(root, cancellationToken);
            transaction.Audit(new AuditEntry("STAFF_EMAIL_CORRECTED", "staffUser", root.Id, "email"));
        }

        var link = await invitations.AddLinkAsync(transaction, root, cancellationToken);
        return new RootAdminLink(linkToken.AddressOf(link.Id), link.ExpiresAt);
    }
}
