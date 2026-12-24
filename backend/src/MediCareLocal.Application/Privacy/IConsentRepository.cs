using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <summary>Everything here takes part in the transaction of the unit of work.</summary>
public interface IConsentRepository
{
    Task AddAsync(Consent consent, CancellationToken cancellationToken);
}
