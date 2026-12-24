using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <summary>Reads consent as it is right now, outside a transaction. Never keep the answer for later.</summary>
public interface IConsentLookup
{
    Task<bool> IsGrantedAsync(ConsentSubject subjectType, string subjectId, string purpose, CancellationToken cancellationToken);

    /// <summary>The latest consent for each purpose that this person ever agreed to.</summary>
    Task<IReadOnlyList<Consent>> ListLatestAsync(ConsentSubject subjectType, string subjectId, CancellationToken cancellationToken);
}
