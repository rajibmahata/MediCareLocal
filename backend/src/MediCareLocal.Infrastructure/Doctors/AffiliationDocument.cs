using MediCareLocal.Domain.Doctors;
using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Doctors;

internal sealed class AffiliationDocument
{
    public const string Collection = "affiliations";

    public ObjectId Id { get; init; }

    public required ObjectId ClinicId { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required AffiliationStatus Status { get; init; }

    /// <summary>A staff user of the clinic.</summary>
    public required ObjectId RequestedBy { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
