using MediCareLocal.Domain.Clinics;
using MongoDB.Bson;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.Infrastructure.Clinics;

internal sealed class ClinicDocument
{
    public const string Collection = "clinics";

    public ObjectId Id { get; init; }

    public required string Name { get; init; }

    public required string Slug { get; init; }

    public required string Email { get; init; }

    public required string Phone { get; init; }

    public required ClinicAddress Address { get; init; }

    public required string PinCode { get; init; }

    /// <summary>GeoJSON, so longitude first.</summary>
    public required GeoJsonPoint<GeoJson2DGeographicCoordinates> Location { get; init; }

    public double? PinDistanceKm { get; init; }

    public required double ServiceRadiusKm { get; init; }

    public required IReadOnlyList<OpeningHoursPart> OpeningHours { get; init; }

    public required IReadOnlyList<string> Languages { get; init; }

    public required IReadOnlyList<string> Facilities { get; init; }

    public string? RegistrationNumber { get; init; }

    public required ClinicStatus Status { get; init; }

    public string? StatusReason { get; init; }

    /// <summary>The latest decision of an admin. The four fields are empty until there is one.</summary>
    public ObjectId? DecisionId { get; init; }

    public ClinicAction? Decision { get; init; }

    public ObjectId? DecidedBy { get; init; }

    public DateTime? DecidedAt { get; init; }

    /// <summary>Since when the clinic waits for a decision, or when it did so the last time.</summary>
    public DateTime? SubmittedAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

/// <summary>Times as text, such as 09:30, because they are times in India and not moments.</summary>
internal sealed record OpeningHoursPart(int Weekday, string Opens, string Closes);
