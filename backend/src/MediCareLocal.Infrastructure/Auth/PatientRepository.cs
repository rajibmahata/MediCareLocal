using MediCareLocal.Application.Auth;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Auth;

internal sealed class PatientRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IPatientRepository
{
    private readonly IMongoCollection<PatientDocument> _patients = database.GetCollection<PatientDocument>(PatientDocument.Collection);

    public async Task<string?> FindIdByPhoneAsync(string phone, CancellationToken cancellationToken)
    {
        var ids = await _patients
            .Find(session.ForRead(), patient => patient.Phone == phone && patient.Status == PatientStatus.Active)
            .Project(patient => patient.Id)
            .Limit(1)
            .ToListAsync(cancellationToken);
        return ids.Count == 0 ? null : ids[0].ToString();
    }

    public async Task<Patient?> FindAsync(string id, CancellationToken cancellationToken) =>
        ObjectId.TryParse(id, out var patientId)
            ? ToPatient(await _patients.Find(session.ForRead(), patient => patient.Id == patientId).SingleOrDefaultAsync(cancellationToken))
            : null;

    public async Task<Patient?> ReadAsync(string id, CancellationToken cancellationToken) =>
        ObjectId.TryParse(id, out var patientId)
            ? ToPatient(await _patients.Find(patient => patient.Id == patientId).SingleOrDefaultAsync(cancellationToken))
            : null;

    public Task SaveAsync(Patient patient, CancellationToken cancellationToken)
    {
        var patientId = ObjectId.Parse(patient.Id);
        return _patients.UpdateOneAsync(
            session.ForWrite(),
            document => document.Id == patientId,
            Builders<PatientDocument>.Update
                .Set(document => document.Status, patient.Status)
                .Set(document => document.UpdatedAt, time.GetUtcNow().UtcDateTime),
            cancellationToken: cancellationToken);
    }

    public Task AddAsync(Patient patient, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return _patients.InsertOneAsync(
            session.ForWrite(),
            new PatientDocument
            {
                Id = ObjectId.Parse(patient.Id),
                Name = patient.Name,
                Email = patient.Email,
                Phone = patient.Phone,
                PhoneVerifiedAt = patient.PhoneVerifiedAt,
                Locale = patient.Locale,
                AdultConfirmedAt = patient.AdultConfirmedAt,
                Status = patient.Status,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    private static Patient? ToPatient(PatientDocument? found) => found is null
        ? null
        : new Patient(
            found.Id.ToString(), found.Name, found.Email, found.Phone, found.PhoneVerifiedAt, found.Locale, found.AdultConfirmedAt, found.Status);
}

internal sealed class PatientDocument
{
    public const string Collection = "patients";

    public ObjectId Id { get; init; }

    public required string Name { get; init; }

    public required string Email { get; init; }

    public required string Phone { get; init; }

    public required DateTime PhoneVerifiedAt { get; init; }

    public required Locale Locale { get; init; }

    public required DateTime AdultConfirmedAt { get; init; }

    public required PatientStatus Status { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
