using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

public interface IPinCodeRepository
{
    /// <summary>Every area whose PIN code starts with these digits. Needs a unit of work.</summary>
    Task<IReadOnlyList<PinArea>> StartingWithAsync(string digits, CancellationToken cancellationToken);

    /// <summary>Adds the areas, or updates the ones with the same key. Needs a unit of work.</summary>
    Task SaveAsync(IReadOnlyCollection<PinArea> areas, CancellationToken cancellationToken);
}
