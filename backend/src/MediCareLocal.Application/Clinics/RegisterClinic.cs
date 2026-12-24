using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

/// <param name="Name">Of the clinic.</param>
/// <param name="Email">Of the owner, who logs in with it.</param>
/// <param name="Phone">As +91 and 10 digits.</param>
/// <param name="Address">Where patients go.</param>
/// <param name="PinCode">Six digits.</param>
/// <param name="Pin">The map pin that the clinic has moved to its door.</param>
/// <param name="NoticeVersion">The privacy notice that was shown.</param>
/// <param name="Locale">The language of that notice.</param>
public sealed record RegisterClinic(
    string Name, string Email, string Phone, ClinicAddress Address, string PinCode, MapPin Pin, string NoticeVersion, Locale Locale);

internal sealed class RegisterClinicValidator : AbstractValidator<RegisterClinic>
{
    public RegisterClinicValidator()
    {
        RuleFor(request => request.Name).MustBeClinicName();
        RuleFor(request => request.Email).MustBeEmail();
        RuleFor(request => request.Phone).MustBeIndianMobile();
        RuleFor(request => request.Address).NotNull().SetValidator(new ClinicRules.AddressValidator());
        RuleFor(request => request.PinCode).MustBePinCode();
        RuleFor(request => request.Pin).Configure(rule => rule.PropertyName = "location").MustBeInIndia();
        RuleFor(request => request.NoticeVersion).Equal(ConsentNotices.CurrentVersion).WithMessage(ConsentNotices.WrongVersion);
        RuleFor(request => request.Locale).Must(ConsentNotices.IsWrittenIn).WithMessage(ConsentNotices.WrongLocale);
    }
}

/// <summary>
/// Registers a clinic as PENDING, records the consent of its owner, and invites the owner by email. The
/// link in that email also proves the address, because there is no login without it.
/// </summary>
public sealed class RegisterClinicHandler(
    IUnitOfWork unitOfWork, IClinicRepository clinics, PinCentres pinCentres, StaffInvitations invitations, StaffConsent consent)
{
    private static readonly RegisterClinicValidator Validator = new();

    public async Task<Result<Clinic>> HandleAsync(RegisterClinic request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => RegisterAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<Clinic>> RegisterAsync(
        ITransaction transaction, RegisterClinic request, CancellationToken cancellationToken)
    {
        var profile = new ClinicProfile
        {
            Name = request.Name.Trim(),
            Phone = request.Phone,
            Address = request.Address.Trimmed(),
            PinCode = request.PinCode,
            Location = request.Pin.ToLocation()!,
        };
        var centre = await pinCentres.FindAsync(profile.PinCode, cancellationToken);
        var clinic = Clinic.Register(EntityId.New(), StaffEmail.Normalize(request.Email), profile, centre);

        var owner = await invitations.InviteAsync(
            transaction, clinic.Email, UserRole.ClinicAdmin, StaffScope.OfClinic(clinic.Id), cancellationToken);
        if (!owner.IsSuccess)
        {
            return owner.Error;
        }

        await clinics.AddAsync(clinic, cancellationToken);
        transaction.Audit(new AuditEntry(
            "CLINIC_REGISTERED", "clinic", clinic.Id, "name", "email", "phone", "address", "pinCode", "location", "status"));
        await consent.AddAsync(transaction, owner.Value, request.NoticeVersion, request.Locale, cancellationToken);
        return clinic;
    }
}
