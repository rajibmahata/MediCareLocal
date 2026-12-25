using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <param name="Name">Of the doctor.</param>
/// <param name="Email">The doctor logs in with it.</param>
/// <param name="CategoryId">A category or a subcategory.</param>
/// <param name="Qualification">Such as MBBS.</param>
/// <param name="Specialisation">Can be empty.</param>
/// <param name="ExperienceYears">Since the doctor started.</param>
/// <param name="RegistrationNumber">Without it, nothing is saved (BR-1).</param>
/// <param name="RegistrationCouncil">The medical council that gave the number.</param>
/// <param name="ContactNumber">Can be empty. It is not public until the doctor allows it.</param>
public sealed record AddDoctor(
    string Name,
    string Email,
    string CategoryId,
    string Qualification,
    string? Specialisation,
    int ExperienceYears,
    string? RegistrationNumber,
    string RegistrationCouncil,
    string? ContactNumber);

internal sealed class AddDoctorValidator : AbstractValidator<AddDoctor>
{
    private const int LongestRegistration = 60;
    private const int LongestText = 120;

    public AddDoctorValidator()
    {
        RuleFor(request => request.Name).MustBeLine(2, LongestText);
        RuleFor(request => request.Email).MustBeEmail();
        RuleFor(request => request.CategoryId).NotEmpty().WithMessage("Needed.");
        RuleFor(request => request.Qualification).MustBeLine(2, LongestText);
        When(request => !string.IsNullOrWhiteSpace(request.Specialisation), () =>
            RuleFor(request => request.Specialisation!).MustBeLine(1, LongestText));
        RuleFor(request => request.ExperienceYears).MustBeYears();
        RuleFor(request => request.RegistrationNumber!).Cascade(CascadeMode.Stop)
            .Must(MedicalRegistration.IsGiven).WithErrorCode(nameof(ErrorCode.RegistrationNumberRequired)).WithMessage("Needed.")
            .Must(number => IsShortLine(number, LongestRegistration)).WithMessage($"Up to {LongestRegistration} characters on one line.");
        RuleFor(request => request.RegistrationCouncil).Cascade(CascadeMode.Stop)
            .Must(MedicalRegistration.IsGiven).WithMessage("Needed.")
            .Must(council => IsShortLine(council, LongestText)).WithMessage($"Up to {LongestText} characters on one line.");
        When(request => !string.IsNullOrWhiteSpace(request.ContactNumber), () =>
            RuleFor(request => request.ContactNumber!).MustBeIndianMobile());
    }

    private static bool IsShortLine(string text, int longest) => text.Trim().Length <= longest && !text.Any(char.IsControl);
}

/// <summary>
/// Adds a doctor to the clinic of the caller. A registration that is new here becomes a PENDING doctor with
/// an invitation. A known one becomes a request that this doctor answers, and the clinic learns nothing
/// about the doctor.
/// </summary>
public sealed class AddDoctorHandler(
    IUnitOfWork unitOfWork,
    IClinicRepository clinics,
    ICategoryRepository categories,
    IDoctorRepository doctors,
    IAffiliationRepository affiliations,
    IStaffUserRepository staff,
    StaffInvitations invitations,
    InvitationLimit limit,
    ICaller caller)
{
    public const string RequestedEvent = "AFFILIATION_REQUESTED";
    public const string AffiliationId = "affiliationId";

    private static readonly AddDoctorValidator Validator = new();

    /// <returns>The new doctor, or nothing when a doctor who is here already gets a message.</returns>
    public async Task<Result<Doctor?>> HandleAsync(AddDoctor request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            var error = invalid.ToError();
            return invalid.Errors.Any(failure => failure.ErrorCode == nameof(ErrorCode.RegistrationNumberRequired))
                ? error with { Code = ErrorCode.RegistrationNumberRequired, Message = "A doctor needs a registration number." }
                : error;
        }

        var registration = MedicalRegistration.Of(request.RegistrationNumber, request.RegistrationCouncil)!;
        return await unitOfWork.RunAsync(
            (transaction, cancel) => AddAsync(transaction, request, registration, cancel), cancellationToken);
    }

    private async Task<Result<Doctor?>> AddAsync(
        ITransaction transaction, AddDoctor request, MedicalRegistration registration, CancellationToken cancellationToken)
    {
        if (await clinics.FindOwnAsync(cancellationToken) is not { } clinic)
        {
            return ClinicErrors.NotFound;
        }

        // As for the front desk: a clinic that nobody has checked may not write to people.
        if (clinic.Status != ClinicStatus.Active)
        {
            return ClinicErrors.NotActive;
        }

        var email = StaffEmail.Normalize(request.Email);
        if (await doctors.FindIdByRegistrationAsync(registration.Key, cancellationToken) is { } knownId)
        {
            var asked = await AskAsync(transaction, clinic.Id, knownId, email, cancellationToken);
            return asked.IsSuccess ? Result.Success<Doctor?>(null) : asked.Error;
        }

        return await CreateAsync(transaction, clinic.Id, request, registration, email, cancellationToken);
    }

    private async Task<Result<Doctor?>> CreateAsync(
        ITransaction transaction,
        string clinicId,
        AddDoctor request,
        MedicalRegistration registration,
        string email,
        CancellationToken cancellationToken)
    {
        // The lock keeps the category from being deleted at the same time.
        if (await categories.LockAsync(request.CategoryId, cancellationToken) is not { Active: true } category
            || (category.ParentId is { } parentId && await categories.FindAsync(parentId, cancellationToken) is not { Active: true }))
        {
            return DoctorErrors.CategoryUnknown;
        }

        if (await limit.CountAsync(email, cancellationToken) is { } tooMany)
        {
            return tooMany;
        }

        var doctor = Doctor.Add(
            EntityId.New(),
            new DoctorIdentity(
                request.Name.Trim(), category.Id, request.Qualification.Trim(), ClinicText.OrNothing(request.Specialisation), registration),
            new DoctorProfile { ExperienceYears = request.ExperienceYears, ContactNumber = ClinicText.OrNothing(request.ContactNumber) });
        var invited = await invitations.InviteAsync(
            transaction, email, UserRole.Doctor, StaffScope.OfDoctor(doctor.Id), cancellationToken);
        if (!invited.IsSuccess)
        {
            return invited.Error;
        }

        await doctors.AddAsync(doctor, cancellationToken);
        transaction.Audit(new AuditEntry(
            "DOCTOR_ADDED", "doctor", doctor.Id,
            "name", "categoryId", "qualification", "specialisation", "experienceYears", "registrationNumber", "registrationCouncil", "contactNumber", "verificationStatus"));

        var link = Affiliation.WithNewDoctor(EntityId.New(), clinicId, doctor.Id, caller.Actor.Id!);
        await affiliations.AddAsync(link, cancellationToken);
        transaction.Audit(new AuditEntry("AFFILIATION_CREATED", "affiliation", link.Id, "clinicId", "doctorId", "status"));
        return doctor;
    }

    private async Task<Result> AskAsync(
        ITransaction transaction, string clinicId, string doctorId, string email, CancellationToken cancellationToken)
    {
        var login = await staff.FindOfDoctorAsync(doctorId, cancellationToken)
            ?? throw new InvalidOperationException("A doctor has no login.");
        var link = await affiliations.FindWithDoctorAsync(doctorId, cancellationToken);
        switch (link?.Status)
        {
            // Asked already. A second message would only disturb the doctor.
            case AffiliationStatus.Requested:
                return Result.Success();

            case AffiliationStatus.Active when login.PasswordHash is not null:
                return DoctorErrors.AlreadyLinked;

            // This clinic added the doctor, and the invitation is lost, too old, or went to a wrong email.
            case AffiliationStatus.Active:
                return await limit.CountAsync(email, cancellationToken) is { } tooManyInvitations
                    ? tooManyInvitations
                    : await invitations.InviteAgainAsync(transaction, login, email, cancellationToken);
        }

        if (await limit.CountAsync(login.Email, cancellationToken) is { } tooMany)
        {
            return tooMany;
        }

        var askedBy = caller.Actor.Id!;
        if (link is null)
        {
            link = Affiliation.Request(EntityId.New(), clinicId, doctorId, askedBy);
            await affiliations.AddAsync(link, cancellationToken);
        }
        else
        {
            link.RequestAgain(askedBy);
            await affiliations.SaveAsync(link, cancellationToken);
        }

        transaction.Audit(new AuditEntry(RequestedEvent, "affiliation", link.Id, "status", "requestedBy"));
        transaction.Publish(new OutboxEvent(RequestedEvent, (AffiliationId, link.Id)));
        return Result.Success();
    }
}
