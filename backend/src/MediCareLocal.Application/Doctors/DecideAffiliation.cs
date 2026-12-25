using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>
/// The doctor who calls accepts a request of a clinic, refuses it, or leaves the clinic. The links to other
/// clinics stay as they are.
/// </summary>
public sealed class DecideAffiliationHandler(IUnitOfWork unitOfWork, IAffiliationRepository affiliations, IDoctorRepository doctors)
{
    public Task<Result<ClinicLink>> HandleAsync(string id, bool accept, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync((transaction, cancel) => DecideAsync(transaction, id, accept, cancel), cancellationToken);

    private async Task<Result<ClinicLink>> DecideAsync(
        ITransaction transaction, string id, bool accept, CancellationToken cancellationToken)
    {
        if (await affiliations.FindAsync(id, cancellationToken) is not { } link)
        {
            return DoctorErrors.LinkNotFound;
        }

        // A doctor without the consent can still leave a clinic, but not join one.
        if (accept && await doctors.FindOwnAsync(cancellationToken) is not { Status: not VerificationStatus.Closed })
        {
            return DoctorErrors.Closed;
        }

        // The same answer twice is fine, for example after a lost connection.
        var affiliation = link.Affiliation;
        if (affiliation.Status == (accept ? AffiliationStatus.Active : AffiliationStatus.Ended))
        {
            return link;
        }

        if (!(accept ? affiliation.Accept() : affiliation.End()))
        {
            return DoctorErrors.LinkAnswered;
        }

        await affiliations.SaveAsync(affiliation, cancellationToken);
        transaction.Audit(new AuditEntry(accept ? "AFFILIATION_ACCEPTED" : "AFFILIATION_ENDED", "affiliation", affiliation.Id, "status"));
        return link;
    }
}
