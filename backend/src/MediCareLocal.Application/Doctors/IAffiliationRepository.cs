using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>A clinic only reaches its own links, and a doctor too. Methods with Read need no transaction.</summary>
public interface IAffiliationRepository
{
    /// <summary>The link of the clinic of the caller to this doctor.</summary>
    Task<Affiliation?> FindWithDoctorAsync(string doctorId, CancellationToken cancellationToken);

    /// <summary>A link of the doctor who calls.</summary>
    Task<ClinicLink?> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>The links and open requests of the doctor who calls, without the ended ones. The oldest is first.</summary>
    Task<IReadOnlyList<ClinicLink>> ReadOfDoctorAsync(CancellationToken cancellationToken);

    /// <summary>For the message to the doctor. Nothing when the link, the clinic, the doctor or the login is missing.</summary>
    Task<LinkRequest?> ReadRequestAsync(string id, CancellationToken cancellationToken);

    /// <summary>For the message about a decision: the ACTIVE clinics where this doctor works, with their email.</summary>
    Task<IReadOnlyList<ClinicContact>> ReadClinicsOfAsync(string doctorId, CancellationToken cancellationToken);

    Task AddAsync(Affiliation affiliation, CancellationToken cancellationToken);

    Task SaveAsync(Affiliation affiliation, CancellationToken cancellationToken);
}

/// <summary>What a doctor sees of a link.</summary>
public sealed record ClinicLink(Affiliation Affiliation, string ClinicName);

/// <summary>A class and not a record, because a record prints its values.</summary>
public sealed class ClinicContact(string id, string email)
{
    public string Id { get; } = id;

    public string Email { get; } = email;
}

/// <summary>A class and not a record, because a record prints its values.</summary>
public sealed class LinkRequest(
    AffiliationStatus status, string clinicName, VerificationStatus doctorStatus, string staffUserId, string email, string? phone)
{
    public AffiliationStatus Status { get; } = status;

    public string ClinicName { get; } = clinicName;

    public VerificationStatus DoctorStatus { get; } = doctorStatus;

    public string StaffUserId { get; } = staffUserId;

    public string Email { get; } = email;

    public string? Phone { get; } = phone;
}
