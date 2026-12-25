using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Search;

/// <summary>No tenant filter here: everyone may open these pages.</summary>
internal sealed class PublicListing(IMongoDatabase database) : IPublicListing
{
    // Many more than one clinic or one doctor has.
    private const int MostLinks = 500;

    private static readonly FilterDefinition<ClinicDocument> IsPublicClinic =
        Builders<ClinicDocument>.Filter.Eq(clinic => clinic.Status, ClinicStatus.Active);

    private static readonly FilterDefinition<DoctorDocument> IsPublicDoctor =
        Builders<DoctorDocument>.Filter.Eq(doctor => doctor.VerificationStatus, VerificationStatus.Verified);

    // A private number is not even read. A card needs none of the others.
    private static readonly ProjectionDefinition<DoctorDocument, DoctorDocument> ForCard = Builders<DoctorDocument>.Projection
        .Exclude(doctor => doctor.ContactNumber)
        .Exclude(doctor => doctor.Bio)
        .Exclude(doctor => doctor.VerificationReason);

    private static readonly FindOptions Limited = new() { MaxTime = ClinicSearch.LongestQuery };

    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);

    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    private readonly IMongoCollection<AffiliationDocument> _links =
        database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection);

    public async Task<ListedClinic?> FindClinicAsync(string slug, CancellationToken cancellationToken)
    {
        var found = await _clinics.Find(IsPublicClinic & Builders<ClinicDocument>.Filter.Eq(clinic => clinic.Slug, slug), Limited)
            .FirstOrDefaultAsync(cancellationToken);
        return found is null
            ? null
            : new ListedClinic(
                found.Id.ToString(),
                found.Slug,
                new ClinicProfile
                {
                    Name = found.Name,
                    Phone = found.Phone,
                    Address = found.Address,
                    PinCode = found.PinCode,
                    Location = ClinicRepository.ToLocation(found.Location.Coordinates),
                    OpeningHours = ClinicRepository.ToOpeningHours(found.OpeningHours),
                });
    }

    public async Task<ListedDoctor?> FindDoctorAsync(string slug, CancellationToken cancellationToken)
    {
        var found = await _doctors.Find(IsPublicDoctor & Builders<DoctorDocument>.Filter.Eq(doctor => doctor.Slug, slug), Limited)
            .FirstOrDefaultAsync(cancellationToken);
        return found is null ? null : ToListed(found);
    }

    public async Task<IReadOnlyList<ListedDoctor>> DoctorsOfAsync(string clinicId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(clinicId);
        var links = await _links.Find(link => link.ClinicId == id && link.Status == AffiliationStatus.Active, Limited)
            .Project(link => link.DoctorId)
            .Limit(MostLinks)
            .ToListAsync(cancellationToken);
        var found = await _doctors.Find(IsPublicDoctor & Builders<DoctorDocument>.Filter.In(doctor => doctor.Id, links), Limited)
            .Project(ForCard)
            .Limit(MostLinks)
            .ToListAsync(cancellationToken);
        return [.. found
            .OrderByDescending(doctor => doctor.RankScore)
            .ThenBy(doctor => doctor.Name, StringComparer.Ordinal)
            .ThenBy(doctor => doctor.Id)
            .Select(ToListed)];
    }

    public async Task<IReadOnlyList<FoundClinic>> ClinicsOfAsync(string doctorId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(doctorId);
        var links = await _links.Find(link => link.DoctorId == id && link.Status == AffiliationStatus.Active, Limited)
            .Project(link => link.ClinicId)
            .Limit(MostLinks)
            .ToListAsync(cancellationToken);
        var found = await _clinics.Find(IsPublicClinic & Builders<ClinicDocument>.Filter.In(clinic => clinic.Id, links), Limited)
            .Project(clinic => new { clinic.Id, clinic.Slug, clinic.Name })
            .Limit(MostLinks)
            .ToListAsync(cancellationToken);
        return [.. found
            .OrderBy(clinic => clinic.Name, StringComparer.Ordinal)
            .ThenBy(clinic => clinic.Id)
            .Select(clinic => new FoundClinic(clinic.Id.ToString(), clinic.Slug, clinic.Name, DistanceKm: null))];
    }

    private static ListedDoctor ToListed(DoctorDocument stored) => new(
        stored.Id.ToString(),
        stored.Slug,
        new DoctorIdentity(
            stored.Name,
            stored.CategoryId.ToString(),
            stored.Qualification,
            stored.Specialisation,
            MedicalRegistration.Of(stored.RegistrationNumber, stored.RegistrationCouncil)
                ?? throw new InvalidOperationException("A stored doctor has no registration number.")),
        new DoctorProfile
        {
            ExperienceYears = stored.ExperienceYears,
            ContactNumber = stored.ContactPublic ? stored.ContactNumber : null,
            ContactPublic = stored.ContactPublic,
            ConsultationFee = stored.ConsultationFee,
            Bio = stored.Bio,
            Education = stored.Education,
            Awards = stored.Awards,
            Links = stored.Links,
            Languages = stored.Languages,
        },
        new DoctorRating(stored.RatingSum, stored.RatingCount),
        stored.HiddenReviewCount);
}
