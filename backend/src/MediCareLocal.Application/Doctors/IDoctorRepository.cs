using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>
/// Methods with Read need no transaction, and are only to show something. The others take part in the unit
/// of work. The own doctor is the one in the access token.
/// </summary>
public interface IDoctorRepository
{
    /// <summary>
    /// The id of the doctor with this <see cref="MedicalRegistration.Key"/>. A clinic asks this about a doctor
    /// who may not be theirs, so it gets no more than the id.
    /// </summary>
    Task<string?> FindIdByRegistrationAsync(string registrationKey, CancellationToken cancellationToken);

    Task AddAsync(Doctor doctor, CancellationToken cancellationToken);

    Task<Doctor?> FindOwnAsync(CancellationToken cancellationToken);

    Task<Doctor?> ReadOwnAsync(CancellationToken cancellationToken);

    /// <summary>The doctors with an ACTIVE link to the clinic of the caller, by name.</summary>
    Task<IReadOnlyList<LinkedDoctor>> ReadOfClinicAsync(CancellationToken cancellationToken);

    /// <summary>Saves the profile and the status. A caller who is another doctor saves nothing.</summary>
    Task SaveAsync(Doctor doctor, CancellationToken cancellationToken);
}

/// <summary>A doctor of a clinic, with the link that a schedule needs.</summary>
public sealed record LinkedDoctor(string AffiliationId, Doctor Doctor);
