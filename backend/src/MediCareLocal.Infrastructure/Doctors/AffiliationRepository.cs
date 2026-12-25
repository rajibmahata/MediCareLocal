using MediCareLocal.Application.Doctors;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Doctors;

internal sealed class AffiliationRepository(IMongoDatabase database, MongoSession session, TenantFilter tenant, TimeProvider time)
    : IAffiliationRepository
{
    // Far more than any doctor has.
    private const int MostLinksOfADoctor = 200;

    private static readonly TenantFields<AffiliationDocument> Owners =
        new() { Clinic = link => link.ClinicId, Doctor = link => link.DoctorId };

    private static readonly FilterDefinitionBuilder<AffiliationDocument> Filter = Builders<AffiliationDocument>.Filter;

    private readonly IMongoCollection<AffiliationDocument> _links =
        database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection);

    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);

    // An admin or the worker has no links. Without this check they would get those of everyone.
    private FilterDefinition<AffiliationDocument> Own => tenant.HasOwner
        ? tenant.Of(Owners)
        : throw new InvalidOperationException("This caller has no links.");

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<Affiliation?> FindWithDoctorAsync(string doctorId, CancellationToken cancellationToken)
    {
        var stored = await _links
            .Find(session.ForRead(), Filter.And(Own, Filter.Eq(link => link.DoctorId, ObjectId.Parse(doctorId))))
            .FirstOrDefaultAsync(cancellationToken);
        return stored is null ? null : ToAffiliation(stored);
    }

    public async Task<ClinicLink?> FindAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out var linkId))
        {
            return null;
        }

        var stored = await _links
            .Find(session.ForRead(), Filter.And(Filter.Eq(link => link.Id, linkId), Own))
            .FirstOrDefaultAsync(cancellationToken);
        if (stored is null)
        {
            return null;
        }

        var name = await _clinics.Find(session.ForRead(), clinic => clinic.Id == stored.ClinicId)
            .Project(clinic => clinic.Name)
            .FirstAsync(cancellationToken);
        return new ClinicLink(ToAffiliation(stored), name);
    }

    public async Task<IReadOnlyList<ClinicLink>> ReadOfDoctorAsync(CancellationToken cancellationToken)
    {
        var links = await _links
            .Find(Filter.And(Own, Filter.In(link => link.Status, [AffiliationStatus.Requested, AffiliationStatus.Active])))
            .SortBy(link => link.CreatedAt).ThenBy(link => link.Id)
            .Limit(MostLinksOfADoctor)
            .ToListAsync(cancellationToken);
        var clinics = await _clinics
            .Find(Builders<ClinicDocument>.Filter.In(clinic => clinic.Id, links.Select(link => link.ClinicId)))
            .Project(clinic => new { clinic.Id, clinic.Name })
            .Limit(MostLinksOfADoctor)
            .ToListAsync(cancellationToken);
        var names = clinics.ToDictionary(clinic => clinic.Id, clinic => clinic.Name);
        return [.. links.Select(link => new ClinicLink(ToAffiliation(link), names[link.ClinicId]))];
    }

    public async Task<LinkRequest?> ReadRequestAsync(string id, CancellationToken cancellationToken)
    {
        var linkId = ObjectId.Parse(id);
        var link = await _links.Find(stored => stored.Id == linkId).FirstOrDefaultAsync(cancellationToken);
        if (link is null)
        {
            return null;
        }

        var clinic = await _clinics.Find(stored => stored.Id == link.ClinicId)
            .Project(stored => new { stored.Name })
            .FirstOrDefaultAsync(cancellationToken);
        var doctor = await database.GetCollection<DoctorDocument>(DoctorDocument.Collection)
            .Find(stored => stored.Id == link.DoctorId)
            .Project(stored => new { stored.VerificationStatus, stored.ContactNumber })
            .FirstOrDefaultAsync(cancellationToken);
        var login = await database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection)
            .Find(stored => stored.DoctorId == link.DoctorId)
            .Project(stored => new { stored.Id, stored.Email })
            .FirstOrDefaultAsync(cancellationToken);
        return clinic is null || doctor is null || login is null
            ? null
            : new LinkRequest(link.Status, clinic.Name, doctor.VerificationStatus, login.Id.ToString(), login.Email, doctor.ContactNumber);
    }

    public async Task<IReadOnlyList<ClinicContact>> ReadClinicsOfAsync(string doctorId, CancellationToken cancellationToken)
    {
        if (tenant.HasOwner)
        {
            throw new InvalidOperationException("Only the worker writes to the clinics of a doctor.");
        }

        var doctor = ObjectId.Parse(doctorId);
        var ids = await _links.Find(link => link.DoctorId == doctor && link.Status == AffiliationStatus.Active)
            .Project(link => link.ClinicId)
            .Limit(MostLinksOfADoctor)
            .ToListAsync(cancellationToken);
        var filter = Builders<ClinicDocument>.Filter;
        var clinics = await _clinics
            .Find(filter.And(filter.In(clinic => clinic.Id, ids), filter.Eq(clinic => clinic.Status, ClinicStatus.Active)))
            .Project(clinic => new { clinic.Id, clinic.Email })
            .Limit(MostLinksOfADoctor)
            .ToListAsync(cancellationToken);
        return [.. clinics.Select(clinic => new ClinicContact(clinic.Id.ToString(), clinic.Email))];
    }

    public Task AddAsync(Affiliation affiliation, CancellationToken cancellationToken)
    {
        var now = Now;
        return _links.InsertOneAsync(
            session.ForWrite(),
            new AffiliationDocument
            {
                Id = ObjectId.Parse(affiliation.Id),
                ClinicId = ObjectId.Parse(affiliation.ClinicId),
                DoctorId = ObjectId.Parse(affiliation.DoctorId),
                Status = affiliation.Status,
                RequestedBy = ObjectId.Parse(affiliation.RequestedBy),
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public Task SaveAsync(Affiliation affiliation, CancellationToken cancellationToken) =>
        _links.UpdateOneAsync(
            session.ForWrite(),
            Filter.And(Filter.Eq(stored => stored.Id, ObjectId.Parse(affiliation.Id)), Own),
            Builders<AffiliationDocument>.Update
                .Set(stored => stored.Status, affiliation.Status)
                .Set(stored => stored.RequestedBy, ObjectId.Parse(affiliation.RequestedBy))
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);

    private static Affiliation ToAffiliation(AffiliationDocument stored) => new(
        stored.Id.ToString(), stored.ClinicId.ToString(), stored.DoctorId.ToString(), stored.Status, stored.RequestedBy.ToString());
}
