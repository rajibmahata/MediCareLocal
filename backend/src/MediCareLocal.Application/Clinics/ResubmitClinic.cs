using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

/// <summary>Sends the rejected clinic of the caller back to the admins, after it has corrected its details.</summary>
public sealed class ResubmitClinicHandler(IUnitOfWork unitOfWork, IClinicRepository clinics, PinCentres pinCentres, TimeProvider time)
{
    private static readonly Error NotRejected = new(ErrorCode.InvalidStateChange, "Only a rejected clinic can be sent again.");

    public Task<Result<Clinic>> HandleAsync(CancellationToken cancellationToken) =>
        unitOfWork.RunAsync(ResubmitAsync, cancellationToken);

    private async Task<Result<Clinic>> ResubmitAsync(ITransaction transaction, CancellationToken cancellationToken)
    {
        if (await clinics.FindOwnAsync(cancellationToken) is not { } clinic)
        {
            return ClinicErrors.NotFound;
        }

        var pinCentre = await pinCentres.FindAsync(clinic.Profile.PinCode, cancellationToken);
        if (!clinic.Resubmit(pinCentre, time.GetUtcNow().UtcDateTime))
        {
            return NotRejected;
        }

        await clinics.SaveAsync(clinic, cancellationToken);
        transaction.Audit(new AuditEntry("CLINIC_RESUBMITTED", "clinic", clinic.Id, "status", "statusReason"));
        transaction.Publish(ClinicEvents.Submitted(clinic));
        return clinic;
    }
}
