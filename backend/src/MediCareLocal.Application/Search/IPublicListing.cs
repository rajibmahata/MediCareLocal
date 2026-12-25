using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Search;

/// <summary>
/// Reads one clinic or doctor for its public page: only ACTIVE clinics and VERIFIED doctors, and only active links
/// between them (BR-2).
/// </summary>
public interface IPublicListing
{
    Task<ListedClinic?> FindClinicAsync(string slug, CancellationToken cancellationToken);

    Task<ListedDoctor?> FindDoctorAsync(string slug, CancellationToken cancellationToken);

    /// <summary>The doctors of a clinic, the best ranked first.</summary>
    Task<IReadOnlyList<ListedDoctor>> DoctorsOfAsync(string clinicId, CancellationToken cancellationToken);

    /// <summary>The clinics where a doctor works, by name. They have no distance.</summary>
    Task<IReadOnlyList<FoundClinic>> ClinicsOfAsync(string doctorId, CancellationToken cancellationToken);
}

/// <summary>What everyone may know about a clinic.</summary>
public sealed record ListedClinic(string Id, string Slug, ClinicProfile Profile);

/// <summary>What everyone may know about a doctor. The contact number is empty when the doctor keeps it private.</summary>
public sealed record ListedDoctor(
    string Id, string Slug, DoctorIdentity Identity, DoctorProfile Profile, DoctorRating Rating, int HiddenReviewCount);
