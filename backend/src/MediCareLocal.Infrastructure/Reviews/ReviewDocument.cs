using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Reviews;

internal sealed class ReviewDocument
{
    public const string Collection = "reviews";

    public ObjectId Id { get; init; }

    public required ObjectId BookingId { get; init; }

    public required ObjectId PatientId { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required ObjectId ClinicId { get; init; }

    public required int Rating { get; init; }

    public required string? Text { get; init; }

    public required string? AuthorDisplayName { get; init; }

    public required bool Visible { get; init; }

    /// <summary>Empty while the review is visible.</summary>
    public DateTime? HiddenAt { get; init; }

    public ObjectId? HiddenBy { get; init; }

    public ReviewReplyDocument? Reply { get; init; }

    /// <summary>When the patient withdrew the consent. It stays for good, so that no new reply can name the patient.</summary>
    public DateTime? TextRemovedAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
