using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Search;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.Infrastructure.Search;

internal sealed class PinCodeRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IPinCodeRepository
{
    private readonly IMongoCollection<PinCodeDocument> _pinCodes =
        database.GetCollection<PinCodeDocument>(PinCodeDocument.Collection);

    // No limit, because an area that is left out would be imported as a new one.
    public async Task<IReadOnlyList<PinArea>> StartingWithAsync(string digits, CancellationToken cancellationToken)
    {
        var found = await _pinCodes
            .Find(session.ForRead(), document => document.PinCode.StartsWith(digits))
            .Project(document => new { document.PinCode, document.Area, document.District, document.State, document.Location })
            .ToListAsync(cancellationToken);
        return [.. found.Select(area => ToArea(area.PinCode, area.Area, area.District, area.State, area.Location))];
    }

    internal static PinArea ToArea(
        string pinCode, string area, string district, string state, GeoJsonPoint<GeoJson2DGeographicCoordinates>? location) =>
        PinArea.Stored(
            new PinAreaKey(pinCode, area, district),
            state,
            location is { Coordinates: var point } ? Location.InIndia(point.Latitude, point.Longitude) : null);

    public Task SaveAsync(IReadOnlyCollection<PinArea> areas, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var update = Builders<PinCodeDocument>.Update;
        var writes = areas.Select(area => new UpdateOneModel<PinCodeDocument>(
            Builders<PinCodeDocument>.Filter.Where(document =>
                document.PinCode == area.Key.PinCode && document.Area == area.Key.Area && document.District == area.Key.District),
            update
                .Set(document => document.State, area.State)
                .Set(document => document.Location, ToPoint(area.Location))
                .Set(document => document.UpdatedAt, now)
                .SetOnInsert(document => document.CreatedAt, now)
                .SetOnInsert(document => document.SchemaVersion, 1))
        {
            IsUpsert = true,
        });
        return _pinCodes.BulkWriteAsync(session.ForWrite(), writes, cancellationToken: cancellationToken);
    }

    private static GeoJsonPoint<GeoJson2DGeographicCoordinates>? ToPoint(Location? location) =>
        location is null ? null : GeoJson.Point(GeoJson.Geographic(location.Longitude, location.Latitude));
}
