using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Doctors;

/// <param name="DoctorId">From the address of the request.</param>
/// <param name="Action">What the admin decides.</param>
/// <param name="Reason">Needed to reject and to suspend. The doctor and the clinics read it. The other decisions ignore it.</param>
/// <param name="ReviewVersion">Needed to approve: the <see cref="DoctorReview.Version"/> that the admin saw.</param>
public sealed record DecideDoctor(string DoctorId, DoctorAction Action, string? Reason, string? ReviewVersion);

internal sealed class DecideDoctorValidator : AbstractValidator<DecideDoctor>
{
    public DecideDoctorValidator()
    {
        RuleFor(request => request.Action).IsInEnum();
        When(request => Doctor.NeedsReason(request.Action) && request.Reason is not null, () =>
            RuleFor(request => request.Reason!).MustBeReason());
        When(request => request.Action == DoctorAction.Approve, () =>
            RuleFor(request => request.ReviewVersion).NotEmpty().WithMessage("Needed to approve."));
    }
}

/// <summary>
/// An admin verifies, rejects, suspends or restores a doctor. A doctor who is not VERIFIED leaves the search at
/// once, and can still log in to read the reason, correct details or withdraw the consent.
/// </summary>
public sealed class DecideDoctorHandler(
    IUnitOfWork unitOfWork,
    IDoctorRepository doctors,
    ICertificateRepository certificates,
    IStaffUserRepository staff,
    IConsentRepository consents,
    ICaller caller,
    TimeProvider time)
{
    public const string DecidedEvent = "DOCTOR_DECIDED";
    public const string DoctorId = "doctorId";
    public const string DecisionId = "decisionId";

    private static readonly DecideDoctorValidator Validator = new();

    public async Task<Result<Doctor>> HandleAsync(DecideDoctor request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        if (Doctor.NeedsReason(request.Action) && string.IsNullOrWhiteSpace(request.Reason))
        {
            return DoctorErrors.ReasonRequired;
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => DecideAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<Doctor>> DecideAsync(
        ITransaction transaction, DecideDoctor request, CancellationToken cancellationToken)
    {
        if (await doctors.FindAsync(request.DoctorId, cancellationToken) is not { } doctor)
        {
            return DoctorErrors.NotFound;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var admin = caller.Actor.Id ?? throw new InvalidOperationException("Only an admin decides.");
        var decision = new DoctorDecision(EntityId.New(), request.Action, admin, now);
        if (!doctor.Decide(decision, request.Reason?.Trim()))
        {
            return DoctorErrors.WrongStatus;
        }

        if (request.Action == DoctorAction.Approve
            && await FindObstacleAsync(doctor, request.ReviewVersion!, now, cancellationToken) is { } obstacle)
        {
            return obstacle;
        }

        await doctors.SaveAsync(doctor, cancellationToken);
        transaction.Audit(new AuditEntry(
            AuditActionOf(request.Action), "doctor", doctor.Id, "verificationStatus", "verificationReason", "decidedBy", "decidedAt"));

        // The certificate was checked, so its time ends. A suspension is not about it.
        if (request.Action is DoctorAction.Approve or DoctorAction.Reject
            && await certificates.SetDeleteAfterAsync(doctor.Id, now + Certificate.KeptAfterDecision, cancellationToken))
        {
            transaction.Audit(new AuditEntry("CERTIFICATE_CHECKED", "doctor", doctor.Id, "deleteAfter"));
        }

        transaction.Publish(new OutboxEvent(DecidedEvent, (DoctorId, doctor.Id), (DecisionId, decision.Id)));
        return doctor;
    }

    private async Task<Error?> FindObstacleAsync(Doctor doctor, string reviewVersion, DateTime now, CancellationToken cancellationToken)
    {
        // A clinic cannot agree for the doctor (decision D-20). So VERIFIED always means that there is a consent.
        var login = await staff.FindOfDoctorAsync(doctor.Id, cancellationToken);
        if (login?.PasswordHash is null
            || !(await consents.FindGrantedAsync(ConsentSubject.Staff, login.Id, cancellationToken))
                .Any(consent => consent.Purpose == ConsentPurposes.StaffAccount))
        {
            return DoctorErrors.NotConfirmed;
        }

        if (await certificates.FindAsync(doctor.Id, cancellationToken) is not { } certificate || !certificate.IsThere(now))
        {
            return DoctorErrors.CertificateMissing;
        }

        return reviewVersion == DoctorReview.VersionOf(doctor, certificate) ? null : DoctorErrors.ChangedMeanwhile;
    }

    private static string AuditActionOf(DoctorAction action) => action switch
    {
        DoctorAction.Approve => "DOCTOR_VERIFIED",
        DoctorAction.Reject => "DOCTOR_REJECTED",
        DoctorAction.Suspend => "DOCTOR_SUSPENDED",
        DoctorAction.Restore => "DOCTOR_RESTORED",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown decision."),
    };
}
