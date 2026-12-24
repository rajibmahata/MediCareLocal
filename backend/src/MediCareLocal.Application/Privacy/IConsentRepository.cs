using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <summary>Everything here takes part in the transaction of the unit of work.</summary>
public interface IConsentRepository
{
    /// <summary>Every consent of this person that is not withdrawn. A purpose can be there once for each notice they agreed to.</summary>
    Task<IReadOnlyList<Consent>> FindGrantedAsync(ConsentSubject subjectType, string subjectId, CancellationToken cancellationToken);

    Task<Consent?> FindLatestAsync(ConsentSubject subjectType, string subjectId, string purpose, CancellationToken cancellationToken);

    Task AddAsync(Consent consent, CancellationToken cancellationToken);

    /// <summary>Saves the time of withdrawal. Nothing else of a consent ever changes.</summary>
    Task SaveAsync(Consent consent, CancellationToken cancellationToken);
}
