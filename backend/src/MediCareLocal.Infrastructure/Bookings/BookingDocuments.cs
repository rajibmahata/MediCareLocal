using MediCareLocal.Domain.Bookings;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MediCareLocal.Infrastructure.Bookings;

/// <summary>No field for a reason, a symptom, a note, an age or a gender. There must never be one.</summary>
internal sealed class BookingDocument
{
    public const string Collection = "bookings";

    public ObjectId Id { get; init; }

    public required ObjectId PatientId { get; init; }

    public required ObjectId ClinicId { get; init; }

    public required ObjectId DoctorId { get; init; }

    public required ObjectId SessionId { get; init; }

    public required ObjectId SlotId { get; init; }

    public required string ServiceDate { get; init; }

    public required DateTime StartAt { get; init; }

    public required int SerialNumber { get; init; }

    public required BookingFor BookingFor { get; init; }

    public required BookingStatus Status { get; init; }

    public required IReadOnlyList<StatusChange> StatusHistory { get; init; }

    /// <summary>Always follows the status, so that the unique index knows which booking has the slot.</summary>
    public required bool SlotActive { get; init; }

    public required string IdempotencyKey { get; init; }

    [BsonIgnoreIfNull]
    public ObjectId? RescheduledFrom { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

/// <summary>The last serial number that was given.</summary>
internal sealed class CounterDocument
{
    public const string Collection = "counters";

    public required string Id { get; init; }

    public required int Value { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
