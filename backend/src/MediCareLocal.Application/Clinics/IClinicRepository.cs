using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

/// <summary>
/// Everything here takes part in the transaction of the unit of work, apart from <see cref="ReadOwnAsync"/> and <see cref="ReadAsync"/>.
/// The own clinic is the one in the access token.
/// </summary>
public interface IClinicRepository
{
    Task AddAsync(Clinic clinic, CancellationToken cancellationToken);

    Task<Clinic?> FindOwnAsync(CancellationToken cancellationToken);

    /// <summary>To show it. Never change a clinic that was read like this.</summary>
    Task<Clinic?> ReadOwnAsync(CancellationToken cancellationToken);

    /// <summary>For the decisions of an admin. Nothing when the id is not that of a clinic.</summary>
    Task<Clinic?> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>For messages. Never change a clinic that was read like this.</summary>
    Task<Clinic?> ReadAsync(string id, CancellationToken cancellationToken);

    /// <summary>Saves the profile, the status and the last decision. A caller from another clinic saves nothing.</summary>
    Task SaveAsync(Clinic clinic, CancellationToken cancellationToken);
}
