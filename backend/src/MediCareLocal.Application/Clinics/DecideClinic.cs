using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Clinics;

/// <param name="ClinicId">From the address of the request.</param>
/// <param name="Action">What the admin decides.</param>
/// <param name="Reason">Needed to reject and to suspend. The clinic reads it. The other decisions ignore it.</param>
public sealed record DecideClinic(string ClinicId, ClinicAction Action, string? Reason);

internal sealed class DecideClinicValidator : AbstractValidator<DecideClinic>
{
    public DecideClinicValidator()
    {
        RuleFor(request => request.Action).IsInEnum();
        When(request => Clinic.NeedsReason(request.Action) && request.Reason is not null, () =>
            RuleFor(request => request.Reason!).MustBeReason());
    }
}

/// <summary>
/// An admin approves, rejects, suspends or restores a clinic. A suspended clinic leaves the search at once.
/// Its staff can still log in, so that its owner can read the reason and withdraw the consent.
/// </summary>
public sealed class DecideClinicHandler(
    IUnitOfWork unitOfWork,
    IClinicRepository clinics,
    IStaffUserRepository staff,
    IConsentRepository consents,
    ICaller caller,
    TimeProvider time)
{
    private static readonly DecideClinicValidator Validator = new();

    public async Task<Result<Clinic>> HandleAsync(DecideClinic request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        if (Clinic.NeedsReason(request.Action) && string.IsNullOrWhiteSpace(request.Reason))
        {
            return ClinicErrors.ReasonRequired;
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => DecideAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<Clinic>> DecideAsync(
        ITransaction transaction, DecideClinic request, CancellationToken cancellationToken)
    {
        if (await clinics.FindAsync(request.ClinicId, cancellationToken) is not { } clinic)
        {
            return ClinicErrors.NotFound;
        }

        var admin = caller.Actor.Id ?? throw new InvalidOperationException("Only an admin decides.");
        var decision = new ClinicDecision(EntityId.New(), request.Action, admin, time.GetUtcNow().UtcDateTime);
        if (!clinic.Decide(decision, request.Reason?.Trim()))
        {
            return ClinicErrors.WrongStatus;
        }

        if (request.Action == ClinicAction.Approve && !await HasReadyOwnerAsync(clinic, cancellationToken))
        {
            return ClinicErrors.OwnerNotConfirmed;
        }

        await clinics.SaveAsync(clinic, cancellationToken);
        transaction.Audit(new AuditEntry(AuditActionOf(request.Action), "clinic", clinic.Id, "status", "statusReason", "decidedBy", "decidedAt"));
        transaction.Publish(ClinicEvents.Decided(clinic.Id, decision.Id));
        return clinic;
    }

    // Anyone can type an email at the registration. Only the invitation proves that it is the email of the owner.
    private async Task<bool> HasReadyOwnerAsync(Clinic clinic, CancellationToken cancellationToken)
    {
        var owner = await staff.FindByEmailAsync(clinic.Email, cancellationToken);
        return owner?.PasswordHash is not null
            && owner.Scope.ClinicId == clinic.Id
            && (await consents.FindGrantedAsync(ConsentSubject.Staff, owner.Id, cancellationToken))
                .Any(consent => consent.Purpose == ConsentPurposes.StaffAccount);
    }

    private static string AuditActionOf(ClinicAction action) => action switch
    {
        ClinicAction.Approve => "CLINIC_APPROVED",
        ClinicAction.Reject => "CLINIC_REJECTED",
        ClinicAction.Suspend => "CLINIC_SUSPENDED",
        ClinicAction.Restore => "CLINIC_RESTORED",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown decision."),
    };
}
