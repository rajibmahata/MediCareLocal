using FluentValidation;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Auth;

/// <param name="ChallengeId">From the answer to <see cref="RequestOtp"/>.</param>
/// <param name="Code">The six digits that the person received.</param>
/// <param name="Profile">Needed on the first login. Ignored when the patient exists.</param>
public sealed record VerifyOtp(string ChallengeId, string Code, NewPatient? Profile);

public sealed record NewPatient(
    string Name, string Email, bool AdultConfirmed, string NoticeVersion, bool WhatsappConsent, Locale Locale);

internal sealed class VerifyOtpValidator : AbstractValidator<VerifyOtp>
{
    public VerifyOtpValidator()
    {
        RuleFor(request => request.ChallengeId).NotEmpty().WithMessage("Needed.");
        RuleFor(request => request.Code).NotNull().Matches(@"\A[0-9]{6}\z").WithMessage("Six digits.");
        RuleFor(request => request.Profile!).SetValidator(new NewPatientValidator()).When(request => request.Profile is not null);
    }
}

internal sealed class NewPatientValidator : AbstractValidator<NewPatient>
{
    public NewPatientValidator()
    {
        RuleFor(profile => profile.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Needed.")
            .Must(name => name.Trim().Length is >= 2 and <= 80).WithMessage("2 to 80 characters.")
            .Must(name => !name.Any(char.IsControl)).WithMessage("Letters only, on one line.");
        RuleFor(profile => profile.Email).MustBeEmail();
        RuleFor(profile => profile.AdultConfirmed).Equal(true).WithMessage("The account holder must be 18 or older.");
        RuleFor(profile => profile.NoticeVersion).Equal(ConsentNotices.CurrentVersion).WithMessage(ConsentNotices.WrongVersion);
        RuleFor(profile => profile.Locale).Must(ConsentNotices.IsWrittenIn).WithMessage(ConsentNotices.WrongLocale);
    }
}

/// <summary>Checks a login code. The first login also creates the patient and records the consent.</summary>
public sealed class VerifyOtpHandler(
    IUnitOfWork unitOfWork,
    IOtpRepository otps,
    IPatientRepository patients,
    IConsentRepository consents,
    ISecrets secrets,
    UserSessions sessions,
    TimeProvider time)
{
    private static readonly VerifyOtpValidator Validator = new();

    // One answer for wrong, expired, used and unknown, so it tells nothing to a person who guesses.
    private static readonly Error Refused = new(ErrorCode.OtpInvalid, "The code is wrong or no longer valid.");

    private static readonly Error ProfileRequired = new(ErrorCode.ProfileRequired, "First login: send the profile with the same code.");

    private enum Outcome
    {
        Refused,
        ProfileRequired,
        LoggedIn,
    }

    public async Task<Result<UserSession>> HandleAsync(VerifyOtp request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        // A wrong code must be counted, so the work succeeds with an outcome that is refused here.
        var checkedCode = await unitOfWork.RunAsync(
            (transaction, cancel) => CheckAsync(transaction, request, cancel), cancellationToken);
        var (outcome, session) = checkedCode.Value;
        return outcome switch
        {
            Outcome.LoggedIn => session!,
            Outcome.ProfileRequired => ProfileRequired,
            _ => Refused,
        };
    }

    private async Task<Result<(Outcome Outcome, UserSession? Session)>> CheckAsync(
        ITransaction transaction, VerifyOtp request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var challenge = await otps.FindAsync(request.ChallengeId, cancellationToken);
        if (challenge is null || !challenge.IsOpen(now))
        {
            return (Outcome.Refused, null);
        }

        if (!secrets.HashMatches(OtpPurposes.Code, OtpPurposes.CodeOf(challenge.Id, request.Code), challenge.CodeHash))
        {
            challenge.CountWrongCode();
            await otps.SaveAsync(challenge, cancellationToken);
            transaction.Audit(new AuditEntry("OTP_REFUSED", "otpChallenge", challenge.Id, "attempts"));
            return (Outcome.Refused, null);
        }

        var phone = secrets.Decrypt(OtpPurposes.Phone, challenge.PhoneEncrypted);
        var patientId = await patients.FindIdByPhoneAsync(phone, cancellationToken);
        if (patientId is null && request.Profile is null)
        {
            // This write matters: many guesses at once then collide and are counted one by one.
            challenge.Confirm(now);
            await otps.SaveAsync(challenge, cancellationToken);
            transaction.Audit(new AuditEntry("OTP_CONFIRMED", "otpChallenge", challenge.Id, "confirmedAt"));
            return (Outcome.ProfileRequired, null);
        }

        challenge.Use(now);
        await otps.SaveAsync(challenge, cancellationToken);
        if (patientId is null)
        {
            patientId = await RegisterAsync(transaction, request.Profile!, phone, now, cancellationToken);
        }
        else
        {
            // Closing the account writes the patient too. So a login at the same time collides with it, and one runs again.
            var patient = await patients.FindAsync(patientId, cancellationToken)
                ?? throw new InvalidOperationException("The patient was found by phone and not by id.");
            await patients.SaveAsync(patient, cancellationToken);
        }

        transaction.Audit(new AuditEntry("PATIENT_LOGGED_IN", "patient", patientId));
        return (Outcome.LoggedIn, await sessions.StartForPatientAsync(patientId, cancellationToken));
    }

    private async Task<string> RegisterAsync(
        ITransaction transaction, NewPatient profile, string phone, DateTime now, CancellationToken cancellationToken)
    {
        var patient = Patient.Register(EntityId.New(), profile.Name.Trim(), profile.Email, phone, profile.Locale, now);
        await patients.AddAsync(patient, cancellationToken);
        transaction.Audit(new AuditEntry(
            "PATIENT_CREATED", "patient", patient.Id, "name", "email", "phone", "phoneVerifiedAt", "locale", "adultConfirmedAt", "status"));

        string[] purposes = profile.WhatsappConsent
            ? [ConsentPurposes.AccountBooking, ConsentPurposes.WhatsappMessages]
            : [ConsentPurposes.AccountBooking];
        foreach (var purpose in purposes)
        {
            var consent = new Consent(
                EntityId.New(), ConsentSubject.Patient, patient.Id, purpose, profile.NoticeVersion, profile.Locale, now);
            await consents.AddAsync(consent, cancellationToken);
            transaction.Audit(new AuditEntry("CONSENT_GRANTED", "consent", consent.Id, "purpose", "noticeVersion", "locale", "grantedAt"));
        }

        return patient.Id;
    }
}
