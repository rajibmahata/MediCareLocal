using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

/// <summary>The fields that change. A field that is null stays as it is.</summary>
public sealed record UpdateOwnClinic
{
    public string? Name { get; init; }

    public string? Phone { get; init; }

    public ClinicAddress? Address { get; init; }

    public string? PinCode { get; init; }

    public MapPin? Pin { get; init; }

    public double? ServiceRadiusKm { get; init; }

    /// <summary>An empty text removes it.</summary>
    public string? RegistrationNumber { get; init; }

    public IReadOnlyList<OpeningTimes>? OpeningHours { get; init; }

    public IReadOnlyList<string>? Languages { get; init; }

    public IReadOnlyList<string>? Facilities { get; init; }
}

internal sealed class UpdateOwnClinicValidator : AbstractValidator<UpdateOwnClinic>
{
    public UpdateOwnClinicValidator()
    {
        When(request => request.Name is not null, () => RuleFor(request => request.Name!).MustBeClinicName());
        When(request => request.Phone is not null, () => RuleFor(request => request.Phone!).MustBeIndianMobile());
        When(request => request.Address is not null, () =>
            RuleFor(request => request.Address!).SetValidator(new ClinicRules.AddressValidator()));
        When(request => request.PinCode is not null, () => RuleFor(request => request.PinCode!).MustBePinCode());
        When(request => request.Pin is not null, () =>
            RuleFor(request => request.Pin!).Configure(rule => rule.PropertyName = "location").MustBeInIndia());
        When(request => request.ServiceRadiusKm is not null, () => RuleFor(request => request.ServiceRadiusKm).MustBeServiceRadius());
        When(request => request.RegistrationNumber is not null, () =>
            RuleFor(request => request.RegistrationNumber!).MustBeRegistrationNumber());
        When(request => request.OpeningHours is not null, () => RuleFor(request => request.OpeningHours!).MustBeOpeningTimes());
        When(request => request.Languages is not null, () => RuleFor(request => request.Languages!).MustBeShortTexts());
        When(request => request.Facilities is not null, () => RuleFor(request => request.Facilities!).MustBeShortTexts());
    }
}

/// <summary>Changes the profile of the clinic of the caller.</summary>
public sealed class UpdateOwnClinicHandler(IUnitOfWork unitOfWork, IClinicRepository clinics, PinCentres pinCentres)
{
    private static readonly UpdateOwnClinicValidator Validator = new();

    private static readonly Error Approved = new(ErrorCode.InvalidStateChange, "An approved clinic keeps its name and PIN code, and its map pin stays within 10 km of the PIN code.");

    public async Task<Result<Clinic>> HandleAsync(UpdateOwnClinic request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => UpdateAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<Clinic>> UpdateAsync(
        ITransaction transaction, UpdateOwnClinic request, CancellationToken cancellationToken)
    {
        if (await clinics.FindOwnAsync(cancellationToken) is not { } clinic)
        {
            return ClinicErrors.NotFound;
        }

        var profile = Apply(request, clinic.Profile);
        var centre = await pinCentres.FindAsync(profile.PinCode, cancellationToken);
        var changed = profile.DifferencesFrom(clinic.Profile).ToArray();
        if (!clinic.Change(profile, centre))
        {
            return clinic.Status == ClinicStatus.Closed ? ClinicErrors.Closed : Approved;
        }

        if (changed.Length > 0)
        {
            await clinics.SaveAsync(clinic, cancellationToken);
            transaction.Audit(new AuditEntry("CLINIC_UPDATED", "clinic", clinic.Id, changed));
        }

        return clinic;
    }

    private static ClinicProfile Apply(UpdateOwnClinic request, ClinicProfile now) => new()
    {
        Name = request.Name?.Trim() ?? now.Name,
        Phone = request.Phone ?? now.Phone,
        Address = request.Address?.Trimmed() ?? now.Address,
        PinCode = request.PinCode ?? now.PinCode,
        Location = request.Pin?.ToLocation() ?? now.Location,
        ServiceRadiusKm = request.ServiceRadiusKm ?? now.ServiceRadiusKm,
        RegistrationNumber = request.RegistrationNumber is { } number ? ClinicText.OrNothing(number) : now.RegistrationNumber,
        OpeningHours = request.OpeningHours is { } times
            ? [.. times.Select(time => time.ToHours()!).OrderBy(hours => hours.Weekday).ThenBy(hours => hours.Opens)]
            : now.OpeningHours,
        Languages = request.Languages is { } languages ? ClinicText.Tidy(languages) : now.Languages,
        Facilities = request.Facilities is { } facilities ? ClinicText.Tidy(facilities) : now.Facilities,
    };
}
