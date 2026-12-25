using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Certificates;

internal sealed class CertificateDocument
{
    public const string Collection = "verificationDocuments";

    public ObjectId Id { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required string StorageKey { get; init; }

    public required string ContentType { get; init; }

    public required string Sha256 { get; init; }

    public required DateTime UploadedAt { get; init; }

    public DateTime? DeleteAfter { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
