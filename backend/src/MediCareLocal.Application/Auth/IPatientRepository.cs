using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Everything here takes part in the transaction of the unit of work, apart from <see cref="ReadAsync"/>.</summary>
public interface IPatientRepository
{
    /// <summary>The id of the active patient with this phone.</summary>
    Task<string?> FindIdByPhoneAsync(string phone, CancellationToken cancellationToken);

    Task<Patient?> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>The patient as saved, without a transaction. For messages.</summary>
    Task<Patient?> ReadAsync(string id, CancellationToken cancellationToken);

    Task AddAsync(Patient patient, CancellationToken cancellationToken);

    /// <summary>Saves the status, which is all that changes so far.</summary>
    Task SaveAsync(Patient patient, CancellationToken cancellationToken);
}
