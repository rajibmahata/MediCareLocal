using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Bookings;

/// <summary>Somebody who holds a slot. There is one document for a person, so nobody holds two slots.</summary>
internal sealed class HoldOwnerDocument
{
    public const string Collection = "holdOwners";

    /// <summary>The hash of the device or the patient.</summary>
    public required string Id { get; init; }

    public required ObjectId SlotId { get; init; }

    public required string HoldTokenHash { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
