using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Reviews;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <param name="Purpose">One of <see cref="ConsentPurposes"/>.</param>
/// <param name="Granted">False withdraws the consent.</param>
/// <param name="NoticeVersion">The notice that was shown. Only checked when consent is given, so nothing stands in the way of a withdrawal.</param>
/// <param name="Locale">The language of that notice. Needed when consent is given.</param>
public sealed record SetConsent(string Purpose, bool Granted, string NoticeVersion, Locale? Locale);

internal sealed class SetConsentValidator : AbstractValidator<SetConsent>
{
    public SetConsentValidator() => When(request => request.Granted, () =>
    {
        RuleFor(request => request.NoticeVersion).Equal(ConsentNotices.CurrentVersion).WithMessage(ConsentNotices.WrongVersion);
        RuleFor(request => request.Locale).Must(locale => locale is { } known && ConsentNotices.IsWrittenIn(known)).WithMessage(ConsentNotices.WrongLocale);
    });
}

/// <summary>Gives or withdraws one consent of the caller. A withdrawal starts its effect in the same transaction.</summary>
public sealed class SetConsentHandler(
    IUnitOfWork unitOfWork,
    IConsentRepository consents,
    IPatientRepository patients,
    IDataRequestRepository dataRequests,
    StaffConsent staffConsent,
    UserSessions sessions,
    BookingCancellation bookings,
    IReviewRepository reviews,
    ICaller caller,
    TimeProvider time)
{
    private static readonly SetConsentValidator Validator = new();

    internal static readonly Error OtherRole = new(ErrorCode.Forbidden, "This purpose does not belong to this role.");
    internal static readonly Error NeverGiven = new(ErrorCode.NotFound, "There is no consent to withdraw.");
    private static readonly Error AccountClosed = new(ErrorCode.InvalidStateChange, "This account is closed.");

    public async Task<Result<Consent>> HandleAsync(SetConsent request, CancellationToken cancellationToken)
    {
        var subject = caller.Actor.ToConsentSubject();
        if (!ConsentPurposes.Of(subject.Type).Contains(request.Purpose))
        {
            return OtherRole;
        }

        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        if (subject.Type == ConsentSubject.Staff)
        {
            return await unitOfWork.RunAsync(
                (transaction, cancel) => staffConsent.SetAsync(transaction, subject.Id, request, cancel), cancellationToken);
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => request.Granted
                ? GrantAsync(transaction, subject.Id, request, cancel)
                : WithdrawAsync(transaction, subject.Id, request.Purpose, cancel),
            cancellationToken);
    }

    private async Task<Result<Consent>> GrantAsync(
        ITransaction transaction, string patientId, SetConsent request, CancellationToken cancellationToken)
    {
        if (await patients.FindAsync(patientId, cancellationToken) is not { Status: PatientStatus.Active } patient)
        {
            return AccountClosed;
        }

        var granted = await consents.FindGrantedAsync(ConsentSubject.Patient, patientId, cancellationToken);
        var same = granted.FirstOrDefault(consent =>
            consent.Purpose == request.Purpose && consent.NoticeVersion == request.NoticeVersion && consent.Locale == request.Locale);
        if (same is not null)
        {
            return same;
        }

        var consent = new Consent(
            EntityId.New(), ConsentSubject.Patient, patientId, request.Purpose, request.NoticeVersion, request.Locale!.Value, time.GetUtcNow().UtcDateTime);
        await consents.AddAsync(consent, cancellationToken);

        // Every change of consent also writes the patient. So a grant and a withdrawal at the same time collide, and one runs again.
        await patients.SaveAsync(patient, cancellationToken);
        transaction.Audit(new AuditEntry("CONSENT_GRANTED", "consent", consent.Id, "purpose", "noticeVersion", "locale", "grantedAt"));
        return consent;
    }

    private async Task<Result<Consent>> WithdrawAsync(
        ITransaction transaction, string patientId, string purpose, CancellationToken cancellationToken)
    {
        var granted = await consents.FindGrantedAsync(ConsentSubject.Patient, patientId, cancellationToken);
        if (!granted.Any(consent => consent.Purpose == purpose))
        {
            var latest = await consents.FindLatestAsync(ConsentSubject.Patient, patientId, purpose, cancellationToken);
            return latest is null ? NeverGiven : latest;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var closesAccount = purpose == ConsentPurposes.AccountBooking;
        var withdrawn = granted.Where(consent => closesAccount || consent.Purpose == purpose).ToList();
        foreach (var consent in withdrawn)
        {
            consent.Withdraw(now);
            await consents.SaveAsync(consent, cancellationToken);
            transaction.Audit(new AuditEntry("CONSENT_WITHDRAWN", "consent", consent.Id, "withdrawnAt"));
        }

        if (withdrawn.Any(consent => consent.Purpose == ConsentPurposes.PublicReview))
        {
            // The rating stays, so nobody can take back a bad one, or repeat it.
            foreach (var reviewId in await reviews.RemoveTextsAsync(patientId, cancellationToken))
            {
                transaction.Audit(new AuditEntry("REVIEW_TEXT_REMOVED", "review", reviewId, "text", "authorDisplayName", "reply"));
            }
        }

        if (await patients.FindAsync(patientId, cancellationToken) is { Status: PatientStatus.Active } patient)
        {
            if (closesAccount)
            {
                await CloseAccountAsync(transaction, patient, now, cancellationToken);
            }

            // As in GrantAsync, this also makes changes at the same time collide.
            await patients.SaveAsync(patient, cancellationToken);
        }

        return withdrawn.Where(consent => consent.Purpose == purpose).MaxBy(consent => consent.GrantedAt)!;
    }

    private async Task CloseAccountAsync(
        ITransaction transaction, Patient patient, DateTime now, CancellationToken cancellationToken)
    {
        patient.Close();
        transaction.Audit(new AuditEntry("PATIENT_CLOSED", "patient", patient.Id, "status"));
        await sessions.EndAllAsync(transaction, UserType.Patient, patient.Id, cancellationToken);

        // A booking that is confirmed at this moment also writes the patient, so one of the two runs again.
        await bookings.CancelUpcomingAsync(transaction, patient.Id, now, cancellationToken);

        var erasure = DataRequest.EraseAfterWithdrawal(EntityId.New(), ConsentSubject.Patient, patient.Id, now);
        await dataRequests.AddAsync(erasure, cancellationToken);
        transaction.Audit(new AuditEntry("DATA_REQUEST_CREATED", "dataRequest", erasure.Id, "type", "status", "dueAt"));
    }
}

public static class ConsentCaller
{
    /// <summary>Whose consent the caller can see and change: only their own.</summary>
    public static (ConsentSubject Type, string Id) ToConsentSubject(this Actor actor) => actor switch
    {
        { Type: ActorType.Patient, Id: { } id } => (ConsentSubject.Patient, id),
        { Type: ActorType.Staff, Id: { } id } => (ConsentSubject.Staff, id),
        _ => throw new InvalidOperationException("Only a person with a login has consents."),
    };
}
