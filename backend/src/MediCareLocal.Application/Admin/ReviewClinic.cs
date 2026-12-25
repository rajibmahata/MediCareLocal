using MediCareLocal.Application.Clinics;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Admin;

/// <param name="Clinic">What the clinic typed.</param>
/// <param name="IsOwnerConfirmed">The owner opened the invitation and gave the consent. Without it there is no approval.</param>
public sealed record ClinicReview(Clinic Clinic, bool IsOwnerConfirmed);

/// <summary>Shows an admin a clinic before the decision.</summary>
public sealed class ReviewClinicHandler(IClinicRepository clinics, IWaitingApprovals approvals)
{
    public async Task<ClinicReview?> HandleAsync(string clinicId, CancellationToken cancellationToken) =>
        await clinics.ReadAsync(clinicId, cancellationToken) is { } clinic
            ? new ClinicReview(clinic, await approvals.IsConfirmedAsync(clinic, cancellationToken))
            : null;
}
