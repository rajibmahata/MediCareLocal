using MediCareLocal.Application.Doctors;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Doctors;

internal sealed class DoctorRepository(IMongoDatabase database, MongoSession session, TenantFilter tenant, TimeProvider time)
    : IDoctorRepository
{
    // Far more than any clinic has.
    private const int MostDoctorsOfAClinic = 500;

    private static readonly TenantFields<DoctorDocument> Owners = new() { Doctor = doctor => doctor.Id };
    private static readonly TenantFields<AffiliationDocument> LinkOwners = new() { Clinic = link => link.ClinicId };

    // What a clinic does not get, because only the doctor needs it.
    private static readonly ProjectionDefinition<DoctorDocument, DoctorDocument> WithoutPrivateFields =
        Builders<DoctorDocument>.Projection.Exclude(doctor => doctor.ContactNumber);

    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    private readonly IMongoCollection<AffiliationDocument> _links =
        database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection);

    // An admin or the worker is no doctor. Without this check they would get any doctor.
    private FilterDefinition<DoctorDocument> Own => tenant.HasOwner
        ? tenant.Of(Owners)
        : throw new InvalidOperationException("This caller is no doctor.");

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<string?> FindIdByRegistrationAsync(string registrationKey, CancellationToken cancellationToken)
    {
        var found = await _doctors.Find(session.ForRead(), doctor => doctor.RegistrationKey == registrationKey)
            .Project(doctor => new { doctor.Id })
            .FirstOrDefaultAsync(cancellationToken);
        return found?.Id.ToString();
    }

    public Task AddAsync(Doctor doctor, CancellationToken cancellationToken)
    {
        var now = Now;
        var (identity, profile) = (doctor.Identity, doctor.Profile);
        return _doctors.InsertOneAsync(
            session.ForWrite(),
            new DoctorDocument
            {
                Id = ObjectId.Parse(doctor.Id),
                Name = identity.Name,
                Slug = doctor.Slug,
                CategoryId = ObjectId.Parse(identity.CategoryId),
                Qualification = identity.Qualification,
                Specialisation = identity.Specialisation,
                ExperienceYears = profile.ExperienceYears,
                RegistrationNumber = identity.Registration.Number,
                RegistrationCouncil = identity.Registration.Council,
                RegistrationKey = identity.Registration.Key,
                ContactNumber = profile.ContactNumber,
                ContactPublic = profile.ContactPublic,
                ConsultationFee = profile.ConsultationFee,
                Bio = profile.Bio,
                Education = profile.Education,
                Awards = profile.Awards,
                Links = profile.Links,
                Languages = profile.Languages,
                VerificationStatus = doctor.Status,
                VerificationReason = doctor.StatusReason,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public async Task<Doctor?> FindOwnAsync(CancellationToken cancellationToken) =>
        ToDoctor(await _doctors.Find(session.ForRead(), Own).FirstOrDefaultAsync(cancellationToken));

    public async Task<Doctor?> ReadOwnAsync(CancellationToken cancellationToken) =>
        ToDoctor(await _doctors.Find(Own).FirstOrDefaultAsync(cancellationToken));

    public async Task<IReadOnlyList<LinkedDoctor>> ReadOfClinicAsync(CancellationToken cancellationToken)
    {
        if (!tenant.HasOwner)
        {
            throw new InvalidOperationException("This caller has no clinic.");
        }

        // The link says whose doctor this is, so the tenant is checked there.
        var links = Builders<AffiliationDocument>.Filter;
        var linked = await _links
            .Find(links.And(tenant.Of(LinkOwners), links.Eq(link => link.Status, AffiliationStatus.Active)))
            .Project(link => new { link.Id, link.DoctorId })
            .Limit(MostDoctorsOfAClinic)
            .ToListAsync(cancellationToken);
        var found = await _doctors
            .Find(Builders<DoctorDocument>.Filter.In(doctor => doctor.Id, linked.Select(link => link.DoctorId)))
            .Project(WithoutPrivateFields)
            .Limit(MostDoctorsOfAClinic)
            .ToListAsync(cancellationToken);
        var linkIds = linked.ToDictionary(link => link.DoctorId, link => link.Id.ToString());
        return [.. found
            .OrderBy(doctor => doctor.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(doctor => doctor.Id)
            .Select(doctor => new LinkedDoctor(linkIds[doctor.Id], ToDoctor(doctor)!))];
    }

    public Task SaveAsync(Doctor doctor, CancellationToken cancellationToken)
    {
        var profile = doctor.Profile;
        var filter = Builders<DoctorDocument>.Filter;
        return _doctors.UpdateOneAsync(
            session.ForWrite(),
            filter.And(filter.Eq(stored => stored.Id, ObjectId.Parse(doctor.Id)), tenant.Of(Owners)),
            Builders<DoctorDocument>.Update
                .Set(stored => stored.ExperienceYears, profile.ExperienceYears)
                .Set(stored => stored.ContactNumber, profile.ContactNumber)
                .Set(stored => stored.ContactPublic, profile.ContactPublic)
                .Set(stored => stored.ConsultationFee, profile.ConsultationFee)
                .Set(stored => stored.Bio, profile.Bio)
                .Set(stored => stored.Education, profile.Education)
                .Set(stored => stored.Awards, profile.Awards)
                .Set(stored => stored.Links, profile.Links)
                .Set(stored => stored.Languages, profile.Languages)
                .Set(stored => stored.VerificationStatus, doctor.Status)
                .Set(stored => stored.VerificationReason, doctor.StatusReason)
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);
    }

    private static Doctor? ToDoctor(DoctorDocument? stored) => stored is null
        ? null
        : new Doctor(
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
                ContactNumber = stored.ContactNumber,
                ContactPublic = stored.ContactPublic,
                ConsultationFee = stored.ConsultationFee,
                Bio = stored.Bio,
                Education = stored.Education,
                Awards = stored.Awards,
                Links = stored.Links,
                Languages = stored.Languages,
            },
            stored.VerificationStatus,
            stored.VerificationReason,
            stored.HideActionsUsed);
}
