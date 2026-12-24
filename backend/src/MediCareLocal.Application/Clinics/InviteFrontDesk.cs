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
    InvitationLimit limit)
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

        if (await limit.CountAsync(email, cancellationToken) is { } tooMany)
        {
            return tooMany;
        }

        var invited = await invitations.InviteAsync(
            transaction, email, UserRole.FrontDesk, StaffScope.OfClinic(clinic.Id), cancellationToken);
        return invited.IsSuccess ? Result.Success() : invited.Error;
    }
}
