using MongoDB.Bson;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.Infrastructure.Search;

internal sealed class PinCodeDocument
{
    public const string Collection = "pinCodes";

    public ObjectId Id { get; init; }

    public required string PinCode { get; init; }

    public required string Area { get; init; }

    public required string District { get; init; }

    public required string State { get; init; }

    /// <summary>GeoJSON, so longitude first.</summary>
    public required GeoJsonPoint<GeoJson2DGeographicCoordinates>? Location { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
