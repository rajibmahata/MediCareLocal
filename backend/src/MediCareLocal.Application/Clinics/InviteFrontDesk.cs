using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

public sealed record InviteFrontDesk(string Email);

internal sealed class InviteFrontDeskValidator : AbstractValidator<InviteFrontDesk>
{
    public InviteFrontDeskValidator() => RuleFor(request => request.Email).MustBeEmail();
}

/// <summary>Invites a person to the front desk of the clinic of the caller. A second invitation sends a new link.</summary>
public sealed class InviteFrontDeskHandler(
    IUnitOfWork unitOfWork,
    IClinicRepository clinics,
    StaffInvitations invitations,
    IOtpRepository sendLimits,
    ISecrets secrets,
    TimeProvider time)
{
    private static readonly InviteFrontDeskValidator Validator = new();

    public async Task<Result> HandleAsync(InviteFrontDesk request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => InviteAsync(transaction, StaffEmail.Normalize(request.Email), cancel), cancellationToken);
    }

    private async Task<Result> InviteAsync(ITransaction transaction, string email, CancellationToken cancellationToken)
    {
        if (await clinics.FindOwnAsync(cancellationToken) is not { } clinic)
        {
            return ClinicErrors.NotFound;
        }

        // An invited email cannot register a clinic, so a clinic that nobody has checked may not invite.
        if (clinic.Status != ClinicStatus.Active)
        {
            return ClinicErrors.NotActive;
        }

        // The same limit as for a password reset, so that nobody can fill the mailbox of another person.
        var limit = await sendLimits.GetSendLimitAsync(secrets.Hash(StaffSecrets.InvitedEmail, email), cancellationToken);
        if (!limit.TrySend(time.GetUtcNow().UtcDateTime, out var wait))
        {
            return new Error(ErrorCode.RateLimited, "Too many invitations for this email.") { RetryAfter = wait };
        }

        var invited = await invitations.InviteAsync(
            transaction, email, UserRole.FrontDesk, StaffScope.OfClinic(clinic.Id), cancellationToken);
        if (!invited.IsSuccess)
        {
            return invited.Error;
        }

        await sendLimits.SaveSendLimitAsync(limit, cancellationToken);
        return Result.Success();
    }
}
