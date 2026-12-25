using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

/// <summary>What is needed for every new clinic, whoever adds it.</summary>
public abstract record NewClinic(string Name, string Email, string Phone, ClinicAddress Address, string PinCode, MapPin Pin);

internal abstract class NewClinicValidator<T> : AbstractValidator<T>
    where T : NewClinic
{
    protected NewClinicValidator()
    {
        RuleFor(request => request.Name).MustBeClinicName();
        RuleFor(request => request.Email).MustBeEmail();
        RuleFor(request => request.Phone).MustBeIndianMobile();
        RuleFor(request => request.Address).NotNull().SetValidator(new ClinicRules.AddressValidator());
        RuleFor(request => request.PinCode).MustBePinCode();
        RuleFor(request => request.Pin).Configure(rule => rule.PropertyName = "location").MustBeInIndia();
    }
}

/// <summary>Adds a PENDING clinic and invites its owner. The use cases call it inside their own transaction.</summary>
public sealed class NewClinics(IClinicRepository clinics, PinCentres pinCentres, StaffInvitations invitations, TimeProvider time)
{
    /// <returns>The clinic and the id of its owner, or IN_USE when the email belongs to another account.</returns>
    internal async Task<Result<(Clinic Clinic, string OwnerId)>> AddAsync(
        ITransaction transaction, NewClinic request, string auditAction, CancellationToken cancellationToken)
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
        var clinic = Clinic.Register(EntityId.New(), StaffEmail.Normalize(request.Email), profile, centre, time.GetUtcNow().UtcDateTime);

        var owner = await invitations.InviteAsync(
            transaction, clinic.Email, UserRole.ClinicAdmin, StaffScope.OfClinic(clinic.Id), cancellationToken);
        if (!owner.IsSuccess)
        {
            return owner.Error;
        }

        await clinics.AddAsync(clinic, cancellationToken);
        transaction.Audit(new AuditEntry(
            auditAction, "clinic", clinic.Id, "name", "email", "phone", "address", "pinCode", "location", "status"));
        return (clinic, owner.Value);
    }
}
