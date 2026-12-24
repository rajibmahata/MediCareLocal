using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <param name="Token">From the link of an invitation or of a password reset.</param>
/// <param name="Password">The new password.</param>
public sealed record AcceptInvitation(string Token, string Password);

internal sealed class AcceptInvitationValidator : AbstractValidator<AcceptInvitation>
{
    public AcceptInvitationValidator()
    {
        RuleFor(request => request.Token).NotEmpty().WithMessage("Needed.");
        RuleFor(request => request.Password).MustBeNewPassword();
    }
}

/// <summary>Sets a password with a link. After that, no older link and no older session of this person works.</summary>
public sealed class AcceptInvitationHandler(
    IUnitOfWork unitOfWork,
    IStaffLinkRepository links,
    IStaffUserRepository staff,
    UserSessions sessions,
    StaffLinkToken linkToken,
    IPasswords passwords,
    ILeakedPasswords leakedPasswords,
    TimeProvider time)
{
    private static readonly AcceptInvitationValidator Validator = new();

    // One answer for a used, an expired and an unknown link.
    private static readonly Error Refused = new(ErrorCode.LinkInvalid, "The link was used, is too old, or is not complete.");

    private static readonly Error Leaked = new(ErrorCode.PasswordLeaked, "This password is on a list of stolen passwords.")
    {
        Fields = new Dictionary<string, string> { ["password"] = "Choose another password." },
    };

    public async Task<Result> HandleAsync(AcceptInvitation request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        if (linkToken.Read(request.Token) is not { } linkId)
        {
            return Refused;
        }

        if (await leakedPasswords.ContainsAsync(request.Password, cancellationToken))
        {
            return Leaked;
        }

        var passwordHash = passwords.Hash(request.Password);
        return await unitOfWork.RunAsync(
            (transaction, cancel) => SetPasswordAsync(transaction, linkId, passwordHash, cancel), cancellationToken);
    }

    private async Task<Result> SetPasswordAsync(
        ITransaction transaction, string linkId, string passwordHash, CancellationToken cancellationToken)
    {
        var link = await links.FindAsync(linkId, cancellationToken);
        if (link?.StaffUserId is not { } staffUserId
            || !link.IsOpen(time.GetUtcNow().UtcDateTime)
            || await staff.FindAsync(staffUserId, cancellationToken) is not { } user)
        {
            return Refused;
        }

        // This ends the link itself too.
        await links.EndAllAsync(user.Id, cancellationToken);
        user.SetPassword(passwordHash);
        await staff.SaveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry(
            link.Purpose == StaffLinkPurpose.Invitation ? "STAFF_INVITATION_ACCEPTED" : "STAFF_PASSWORD_RESET",
            "staffUser", user.Id, "passwordHash", "failedLogins", "lockedUntil"));

        // A person who sets a new password because somebody knows the old one must get rid of that somebody.
        await sessions.EndAllAsync(transaction, UserType.Staff, user.Id, cancellationToken);
        return Result.Success();
    }
}
