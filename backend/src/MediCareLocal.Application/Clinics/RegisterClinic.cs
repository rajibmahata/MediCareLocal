using FluentValidation;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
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
    string Name, string Email, string Phone, ClinicAddress Address, string PinCode, MapPin Pin, string NoticeVersion, Locale Locale)
    : NewClinic(Name, Email, Phone, Address, PinCode, Pin);

internal sealed class RegisterClinicValidator : NewClinicValidator<RegisterClinic>
{
    public RegisterClinicValidator()
    {
        RuleFor(request => request.NoticeVersion).Equal(ConsentNotices.CurrentVersion).WithMessage(ConsentNotices.WrongVersion);
        RuleFor(request => request.Locale).Must(ConsentNotices.IsWrittenIn).WithMessage(ConsentNotices.WrongLocale);
    }
}

/// <summary>
/// Registers a clinic as PENDING, records the consent of its owner, and invites the owner by email. The
/// link in that email also proves the address, because there is no login without it.
/// </summary>
public sealed class RegisterClinicHandler(IUnitOfWork unitOfWork, NewClinics newClinics, StaffConsent consent)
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
        var added = await newClinics.AddAsync(transaction, request, "CLINIC_REGISTERED", cancellationToken);
        if (!added.IsSuccess)
        {
            return added.Error;
        }

        var (clinic, ownerId) = added.Value;
        await consent.AddAsync(transaction, ownerId, request.NoticeVersion, request.Locale, cancellationToken);
        transaction.Publish(ClinicEvents.Submitted(clinic));
        return clinic;
    }
}
