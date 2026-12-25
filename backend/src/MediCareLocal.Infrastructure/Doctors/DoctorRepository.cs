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
    private const int MostWithSameNumber = 20;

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
                RegistrationNumberKey = identity.Registration.NumberKey,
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
                SubmittedAt = doctor.SubmittedAt,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public async Task<Doctor?> FindOwnAsync(CancellationToken cancellationToken) =>
        ToDoctor(await _doctors.Find(session.ForRead(), Own).FirstOrDefaultAsync(cancellationToken));

    public async Task<Doctor?> ReadOwnAsync(CancellationToken cancellationToken) =>
        ToDoctor(await _doctors.Find(Own).FirstOrDefaultAsync(cancellationToken));

    public async Task<Doctor?> FindAsync(string id, CancellationToken cancellationToken) =>
        ObjectId.TryParse(id, out var doctorId)
            ? ToDoctor(await _doctors.Find(session.ForRead(), await ReachAsync(doctorId, cancellationToken)).FirstOrDefaultAsync(cancellationToken))
            : null;

    public async Task<Doctor?> ReadAsync(string id, CancellationToken cancellationToken)
    {
        RefuseTenants();
        return ObjectId.TryParse(id, out var doctorId)
            ? ToDoctor(await _doctors.Find(doctor => doctor.Id == doctorId).FirstOrDefaultAsync(cancellationToken))
            : null;
    }

    public async Task<IReadOnlyList<Doctor>> ReadWithSameNumberAsync(Doctor doctor, CancellationToken cancellationToken)
    {
        RefuseTenants();
        var (id, number) = (ObjectId.Parse(doctor.Id), doctor.Identity.Registration.NumberKey);
        var found = await _doctors.Find(other => other.RegistrationNumberKey == number && other.Id != id)
            .SortBy(other => other.Id)
            .Project(WithoutPrivateFields)
            .Limit(MostWithSameNumber)
            .ToListAsync(cancellationToken);
        return [.. found.Select(other => ToDoctor(other)!)];
    }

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

    public async Task SaveAsync(Doctor doctor, CancellationToken cancellationToken)
    {
        var (identity, profile, decision) = (doctor.Identity, doctor.Profile, doctor.LastDecision);
        await _doctors.UpdateOneAsync(
            session.ForWrite(),
            await ReachAsync(ObjectId.Parse(doctor.Id), cancellationToken),
            Builders<DoctorDocument>.Update
                .Set(stored => stored.Name, identity.Name)
                .Set(stored => stored.Slug, doctor.Slug)
                .Set(stored => stored.RegistrationNumber, identity.Registration.Number)
                .Set(stored => stored.RegistrationCouncil, identity.Registration.Council)
                .Set(stored => stored.RegistrationKey, identity.Registration.Key)
                .Set(stored => stored.RegistrationNumberKey, identity.Registration.NumberKey)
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
                .Set(stored => stored.SubmittedAt, doctor.SubmittedAt)
                .Set(stored => stored.DecisionId, decision is null ? null : ObjectId.Parse(decision.Id))
                .Set(stored => stored.Decision, decision?.Action)
                .Set(stored => stored.DecidedBy, decision is null ? null : ObjectId.Parse(decision.By))
                .Set(stored => stored.DecidedAt, decision?.At)
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);
    }

    /// <summary>The doctor with this id, if the caller may reach them. A clinic may when there is an ACTIVE link.</summary>
    private async Task<FilterDefinition<DoctorDocument>> ReachAsync(ObjectId id, CancellationToken cancellationToken)
    {
        var filter = Builders<DoctorDocument>.Filter;
        var links = Builders<AffiliationDocument>.Filter;
        var isLinked = tenant.HasOwner && await _links
            .Find(session.ForRead(), links.And(
                tenant.Of(LinkOwners),
                links.Eq(link => link.DoctorId, id),
                links.Eq(link => link.Status, AffiliationStatus.Active)))
            .AnyAsync(cancellationToken);
        return isLinked
            ? filter.Eq(doctor => doctor.Id, id)
            : filter.And(filter.Eq(doctor => doctor.Id, id), tenant.Of(Owners));
    }

    private void RefuseTenants()
    {
        if (tenant.HasOwner)
        {
            throw new InvalidOperationException("Only admins and the worker reach every doctor.");
        }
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
            stored.HideActionsUsed,
            stored is { DecisionId: { } decisionId, Decision: { } action, DecidedBy: { } by, DecidedAt: { } at }
                ? new DoctorDecision(decisionId.ToString(), action, by.ToString(), at)
                : null,
            stored.SubmittedAt);
}
