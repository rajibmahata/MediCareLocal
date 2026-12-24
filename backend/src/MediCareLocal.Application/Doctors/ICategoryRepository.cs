using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

public interface ICategoryRepository
{
    /// <summary>All categories, in no order. Needs no transaction.</summary>
    Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken);

    Task<Category?> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// Finds a category that the transaction is about to refer to, as the parent of a category or as the
    /// category of a doctor. It also writes to it, so a deletion or a move at the same time collides, and one
    /// of the two runs again.
    /// </summary>
    Task<Category?> LockAsync(string id, CancellationToken cancellationToken);

    Task<bool> HasSubcategoriesAsync(string id, CancellationToken cancellationToken);

    Task<bool> HasDoctorsAsync(string id, CancellationToken cancellationToken);

    Task AddAsync(Category category, CancellationToken cancellationToken);

    Task SaveAsync(Category category, CancellationToken cancellationToken);

    Task DeleteAsync(string id, CancellationToken cancellationToken);
}
