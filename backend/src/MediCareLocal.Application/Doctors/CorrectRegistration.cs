using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>What an admin compares with the certificate.</summary>
public sealed record CorrectRegistration(string Name, string? RegistrationNumber, string RegistrationCouncil);

internal sealed class CorrectRegistrationValidator : AbstractValidator<CorrectRegistration>
{
    public CorrectRegistrationValidator()
    {
        RuleFor(request => request.Name).MustBeLine(2, 120);
        RuleFor(request => request.RegistrationNumber!).MustBeRegistrationNumber();
        RuleFor(request => request.RegistrationCouncil).MustBeCouncil();
    }
}

/// <summary>
/// The doctor who calls corrects the own name and registration, and an admin checks them again. A clinic cannot
/// do it, because the doctor may work at others too, and would leave the search there.
/// </summary>
public sealed class CorrectRegistrationHandler(IUnitOfWork unitOfWork, IDoctorRepository doctors, TimeProvider time)
{
    private static readonly CorrectRegistrationValidator Validator = new();

    public async Task<Result<Doctor>> HandleAsync(CorrectRegistration request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToDoctorError();
        }

        var registration = MedicalRegistration.Of(request.RegistrationNumber, request.RegistrationCouncil)!;
        return await unitOfWork.RunAsync(
            (transaction, cancel) => CorrectAsync(transaction, request.Name.Trim(), registration, cancel), cancellationToken);
    }

    private async Task<Result<Doctor>> CorrectAsync(
        ITransaction transaction, string name, MedicalRegistration registration, CancellationToken cancellationToken)
    {
        if (await doctors.FindOwnAsync(cancellationToken) is not { } doctor)
        {
            return DoctorErrors.NotFound;
        }

        var (before, statusBefore) = (doctor.Identity, doctor.Status);
        if (!doctor.Correct(name, registration, time.GetUtcNow().UtcDateTime))
        {
            return DoctorErrors.WrongStatus;
        }

        if (doctor.Identity == before)
        {
            return doctor;
        }

        if (await doctors.FindIdByRegistrationAsync(registration.Key, cancellationToken) is { } knownId && knownId != doctor.Id)
        {
            return DoctorErrors.RegistrationInUse;
        }

        await doctors.SaveAsync(doctor, cancellationToken);
        (string Field, bool IsChanged)[] fields =
        [
            ("name", name != before.Name),
            ("registrationNumber", registration.Number != before.Registration.Number),
            ("registrationCouncil", registration.Council != before.Registration.Council),
            ("verificationStatus", doctor.Status != statusBefore),
        ];
        transaction.Audit(new AuditEntry(
            "DOCTOR_CORRECTED", "doctor", doctor.Id, [.. fields.Where(field => field.IsChanged).Select(field => field.Field)]));
        return doctor;
    }
}
