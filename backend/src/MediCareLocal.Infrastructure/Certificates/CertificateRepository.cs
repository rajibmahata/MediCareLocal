using MediCareLocal.Application.Doctors;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Certificates;

internal sealed class CertificateRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : ICertificateRepository
{
    private const int MostAtOnce = 100;

    private readonly IMongoCollection<CertificateDocument> _certificates =
        database.GetCollection<CertificateDocument>(CertificateDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<Certificate?> FindAsync(string doctorId, CancellationToken cancellationToken)
    {
        var doctor = ObjectId.Parse(doctorId);
        return ToCertificate(await _certificates.Find(session.ForRead(), stored => stored.DoctorId == doctor).FirstOrDefaultAsync(cancellationToken));
    }

    public async Task<Certificate?> ReadAsync(string doctorId, CancellationToken cancellationToken)
    {
        var doctor = ObjectId.Parse(doctorId);
        return ToCertificate(await _certificates.Find(stored => stored.DoctorId == doctor).FirstOrDefaultAsync(cancellationToken));
    }

    public async Task<Certificate?> ReplaceAsync(Certificate certificate, CancellationToken cancellationToken)
    {
        var doctor = ObjectId.Parse(certificate.DoctorId);
        var replaced = await _certificates.FindOneAndDeleteAsync(
            session.ForWrite(), stored => stored.DoctorId == doctor, cancellationToken: cancellationToken);
        var now = Now;
        await _certificates.InsertOneAsync(
            session.ForWrite(),
            new CertificateDocument
            {
                Id = ObjectId.Parse(certificate.Id),
                DoctorId = doctor,
                StorageKey = certificate.StorageKey,
                ContentType = certificate.ContentType,
                Sha256 = certificate.Sha256,
                UploadedAt = certificate.UploadedAt,
                DeleteAfter = certificate.DeleteAfter,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
        return ToCertificate(replaced);
    }

    public async Task<bool> SetDeleteAfterAsync(string doctorId, DateTime deleteAfter, CancellationToken cancellationToken)
    {
        var doctor = ObjectId.Parse(doctorId);
        var now = Now;
        var result = await _certificates.UpdateOneAsync(
            session.ForWrite(),
            stored => stored.DoctorId == doctor && (stored.DeleteAfter == null || stored.DeleteAfter > now),
            Builders<CertificateDocument>.Update.Set(stored => stored.DeleteAfter, deleteAfter).Set(stored => stored.UpdatedAt, now),
            cancellationToken: cancellationToken);
        return result.MatchedCount > 0;
    }

    public async Task<IReadOnlyList<Certificate>> RemoveDueAsync(DateTime now, CancellationToken cancellationToken)
    {
        var due = await _certificates.Find(session.ForRead(), stored => stored.DeleteAfter <= now)
            .Limit(MostAtOnce)
            .ToListAsync(cancellationToken);
        if (due.Count > 0)
        {
            // A new certificate or decision at the same time collides with this, and then it runs again.
            await _certificates.DeleteManyAsync(
                session.ForWrite(),
                Builders<CertificateDocument>.Filter.In(stored => stored.Id, due.Select(stored => stored.Id)),
                cancellationToken: cancellationToken);
        }

        return [.. due.Select(stored => ToCertificate(stored)!)];
    }

    public async Task<IReadOnlySet<string>> ReadKnownKeysAsync(IReadOnlyCollection<string> storageKeys, CancellationToken cancellationToken)
    {
        var known = await _certificates
            .Find(Builders<CertificateDocument>.Filter.In(stored => stored.StorageKey, storageKeys))
            .Project(stored => stored.StorageKey)
            .Limit(storageKeys.Count)
            .ToListAsync(cancellationToken);
        return known.ToHashSet(StringComparer.Ordinal);
    }

    private static Certificate? ToCertificate(CertificateDocument? stored) => stored is null
        ? null
        : new Certificate(
            stored.Id.ToString(),
            stored.DoctorId.ToString(),
            stored.StorageKey,
            stored.ContentType,
            stored.Sha256,
            stored.UploadedAt,
            stored.DeleteAfter);
}
