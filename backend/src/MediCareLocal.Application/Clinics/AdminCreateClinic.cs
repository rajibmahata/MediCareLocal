using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

public sealed record AdminCreateClinic(string Name, string Email, string Phone, ClinicAddress Address, string PinCode, MapPin Pin)
    : NewClinic(Name, Email, Phone, Address, PinCode, Pin);

internal sealed class AdminCreateClinicValidator : NewClinicValidator<AdminCreateClinic>;

/// <summary>
/// An admin adds a clinic and invites its owner. Nobody can consent for someone else, so the owner accepts
/// the privacy notice after the first login, and the clinic cannot be approved before that (decision D-21).
/// </summary>
public sealed class AdminCreateClinicHandler(IUnitOfWork unitOfWork, NewClinics newClinics)
{
    private static readonly AdminCreateClinicValidator Validator = new();

    public async Task<Result<Clinic>> HandleAsync(AdminCreateClinic request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => CreateAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<Clinic>> CreateAsync(
        ITransaction transaction, AdminCreateClinic request, CancellationToken cancellationToken)
    {
        var added = await newClinics.AddAsync(transaction, request, "CLINIC_CREATED", cancellationToken);
        return added.IsSuccess ? added.Value.Clinic : added.Error;
    }
}
