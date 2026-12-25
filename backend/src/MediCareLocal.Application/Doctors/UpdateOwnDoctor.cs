using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>The fields that change. A field that is null stays as it is.</summary>
public sealed record UpdateOwnDoctor
{
    public int? ExperienceYears { get; init; }

    /// <summary>An empty text removes it.</summary>
    public string? ContactNumber { get; init; }

    public bool? ContactPublic { get; init; }

    public int? ConsultationFee { get; init; }

    /// <summary>An empty text removes it.</summary>
    public string? Bio { get; init; }

    public IReadOnlyList<string>? Education { get; init; }

    public IReadOnlyList<string>? Awards { get; init; }

    public IReadOnlyList<WebLink>? Links { get; init; }

    public IReadOnlyList<string>? Languages { get; init; }
}

internal sealed class UpdateOwnDoctorValidator : AbstractValidator<UpdateOwnDoctor>
{
    public UpdateOwnDoctorValidator()
    {
        When(request => request.ExperienceYears is not null, () =>
            RuleFor(request => request.ExperienceYears!.Value).Configure(rule => rule.PropertyName = "experienceYears").MustBeYears());
        When(request => !string.IsNullOrWhiteSpace(request.ContactNumber), () =>
            RuleFor(request => request.ContactNumber!).MustBeIndianMobile());
        When(request => request.ConsultationFee is not null, () =>
            RuleFor(request => request.ConsultationFee!.Value).Configure(rule => rule.PropertyName = "consultationFee").MustBeFee());
        When(request => request.Bio is not null, () => RuleFor(request => request.Bio!).MustBeBio());
        When(request => request.Education is not null, () => RuleFor(request => request.Education!).MustBeEntries());
        When(request => request.Awards is not null, () => RuleFor(request => request.Awards!).MustBeEntries());
        When(request => request.Links is not null, () => RuleFor(request => request.Links!).MustBeLinks());
        When(request => request.Languages is not null, () => RuleFor(request => request.Languages!).MustBeShortTexts());
    }
}

/// <summary>Changes the profile of the doctor who calls. What an admin has checked is not part of it.</summary>
public sealed class UpdateOwnDoctorHandler(IUnitOfWork unitOfWork, IDoctorRepository doctors)
{
    private static readonly UpdateOwnDoctorValidator Validator = new();

    public async Task<Result<Doctor>> HandleAsync(UpdateOwnDoctor request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => UpdateAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<Doctor>> UpdateAsync(
        ITransaction transaction, UpdateOwnDoctor request, CancellationToken cancellationToken)
    {
        if (await doctors.FindOwnAsync(cancellationToken) is not { } doctor)
        {
            return DoctorErrors.NotFound;
        }

        var profile = Apply(request, doctor.Profile);
        var changed = profile.DifferencesFrom(doctor.Profile).ToArray();
        if (!doctor.Change(profile))
        {
            return DoctorErrors.Closed;
        }

        if (changed.Length > 0)
        {
            await doctors.SaveAsync(doctor, cancellationToken);
            transaction.Audit(new AuditEntry("DOCTOR_UPDATED", "doctor", doctor.Id, changed));
        }

        return doctor;
    }

    private static DoctorProfile Apply(UpdateOwnDoctor request, DoctorProfile now) => new()
    {
        ExperienceYears = request.ExperienceYears ?? now.ExperienceYears,
        ContactNumber = request.ContactNumber is { } number ? ClinicText.OrNothing(number) : now.ContactNumber,
        ContactPublic = request.ContactPublic ?? now.ContactPublic,
        ConsultationFee = request.ConsultationFee ?? now.ConsultationFee,
        Bio = request.Bio is { } bio ? ClinicText.OrNothing(bio) : now.Bio,
        Education = request.Education is { } education ? ClinicText.Tidy(education) : now.Education,
        Awards = request.Awards is { } awards ? ClinicText.Tidy(awards) : now.Awards,
        Links = request.Links is { } links ? [.. links.Select(link => link with { Label = link.Label.Trim() }).Distinct()] : now.Links,
        Languages = request.Languages is { } languages ? ClinicText.Tidy(languages) : now.Languages,
    };
}
