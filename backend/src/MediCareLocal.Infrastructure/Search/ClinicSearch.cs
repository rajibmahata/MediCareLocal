using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Search;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.Infrastructure.Search;

/// <summary>No tenant filter here: everyone may search.</summary>
internal sealed class ClinicSearch(IMongoDatabase database) : IClinicSearch
{
    /// <summary>Everyone may search, so one slow query must not keep the database busy.</summary>
    internal static readonly TimeSpan LongestQuery = TimeSpan.FromSeconds(2);

    private const string DistanceKm = "distanceKm";

    // MongoDB measures in metres on a sphere of its own size. This gives the kilometres of Location.DistanceKmTo.
    private const double MongoEarthRadiusMetres = 6378100;
    private const double KmPerMetre = Location.EarthRadiusKm / MongoEarthRadiusMetres;

    // Many more than one PIN code or one doctor has.
    private const int MostClinicsOfAPinCode = 1000;
    private const int MostLinks = 10000;

    // Enough to find five PIN codes, unless one of them has very many clinics.
    private const int MostNearestClinics = 500;

    private static readonly FilterDefinitionBuilder<ClinicDocument> Filter = Builders<ClinicDocument>.Filter;

    private static readonly FilterDefinition<ClinicDocument> IsPublic = Filter.Eq(clinic => clinic.Status, ClinicStatus.Active);

    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);

    private readonly IMongoCollection<AffiliationDocument> _links =
        database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection);

    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    public async Task<IReadOnlyList<FoundClinic>> AroundAsync(
        Location centre, string? exceptPinCode, SearchCursor? after, int most, CancellationToken cancellationToken)
    {
        var isInRadius = new BsonDocument("$expr", new BsonDocument("$lte", new BsonArray { $"${DistanceKm}", "$serviceRadiusKm" }));
        var found = await _clinics.Aggregate(new AggregateOptions { MaxTime = LongestQuery })
            .AppendStage(Near(
                centre,
                exceptPinCode is null ? IsPublic : IsPublic & Filter.Ne(clinic => clinic.PinCode, exceptPinCode),
                ClinicProfile.MostServiceRadiusKm))
            .Match(after is null ? isInRadius : new BsonDocument("$and", new BsonArray { isInRadius, IsAfter(after) }))
            .Sort(new BsonDocument { [DistanceKm] = 1, ["_id"] = 1 })
            .Limit(most)
            .Project(new BsonDocument { ["slug"] = 1, ["name"] = 1, [DistanceKm] = 1 })
            .ToListAsync(cancellationToken);
        return [.. found.Select(clinic => new FoundClinic(
            clinic["_id"].ToString()!, clinic["slug"].AsString, clinic["name"].AsString, clinic[DistanceKm].AsDouble))];
    }

    public async Task<IReadOnlyList<FoundClinic>> InPinCodeAsync(string pinCode, Location? centre, CancellationToken cancellationToken)
    {
        var found = await _clinics.Find(IsPublic & Filter.Eq(clinic => clinic.PinCode, pinCode))
            .Project(clinic => new { clinic.Id, clinic.Slug, clinic.Name, clinic.Location })
            .Limit(MostClinicsOfAPinCode)
            .ToListAsync(cancellationToken);
        return [.. found.Select(clinic => new FoundClinic(
            clinic.Id.ToString(), clinic.Slug, clinic.Name, centre?.DistanceKmTo(ClinicRepository.ToLocation(clinic.Location.Coordinates))))];
    }

    public async Task<IReadOnlySet<string>> PinCodesWithClinicsAsync(
        IReadOnlyCollection<string> pinCodes, CancellationToken cancellationToken)
    {
        using var found = await _clinics.DistinctAsync(
            clinic => clinic.PinCode, IsPublic & Filter.In(clinic => clinic.PinCode, pinCodes), cancellationToken: cancellationToken);
        return (await found.ToListAsync(cancellationToken)).ToHashSet();
    }

    public async Task<IReadOnlyList<NearbyClinic>> NearestPinCodesAsync(Location centre, int most, CancellationToken cancellationToken)
    {
        var found = await _clinics.Aggregate(new AggregateOptions { MaxTime = LongestQuery })
            .AppendStage(Near(centre, IsPublic, mostKm: null))
            .Limit(MostNearestClinics)
            .Project(new BsonDocument { ["pinCode"] = 1, ["address"] = 1, ["location"] = 1, [DistanceKm] = 1 })
            .ToListAsync(cancellationToken);
        return [.. found
            .DistinctBy(clinic => clinic["pinCode"].AsString)
            .Take(most)
            .Select(clinic =>
            {
                var (address, point) = (clinic["address"], clinic["location"]["coordinates"]);
                return new NearbyClinic(
                    clinic["pinCode"].AsString,
                    address["city"].AsString,
                    address["district"].AsString,
                    ClinicRepository.ToLocation(GeoJson.Geographic(point[0].ToDouble(), point[1].ToDouble())),
                    clinic[DistanceKm].AsDouble);
            })];
    }

    public async Task<ILookup<string, WorkingDoctor>> DoctorsAsync(
        IReadOnlyCollection<string> clinicIds, CancellationToken cancellationToken)
    {
        var links = await _links
            .Find(
                Builders<AffiliationDocument>.Filter.In(link => link.ClinicId, clinicIds.Select(ObjectId.Parse))
                    & Builders<AffiliationDocument>.Filter.Eq(link => link.Status, AffiliationStatus.Active),
                new FindOptions { MaxTime = LongestQuery })
            .Project(link => new { link.ClinicId, link.DoctorId })
            .Limit(MostLinks)
            .ToListAsync(cancellationToken);
        var doctors = await _doctors
            .Find(
                Builders<DoctorDocument>.Filter.In(doctor => doctor.Id, links.Select(link => link.DoctorId).Distinct())
                    & Builders<DoctorDocument>.Filter.Eq(doctor => doctor.VerificationStatus, VerificationStatus.Verified),
                new FindOptions { MaxTime = LongestQuery })
            .Project(doctor => new { doctor.Id, doctor.CategoryId, doctor.ConsultationFee, doctor.RatingSum, doctor.RatingCount })
            .Limit(MostLinks)
            .ToListAsync(cancellationToken);
        var byId = doctors.ToDictionary(doctor => doctor.Id, doctor => new WorkingDoctor(
            doctor.Id.ToString(),
            doctor.CategoryId.ToString(),
            doctor.ConsultationFee,
            new DoctorRating(doctor.RatingSum, doctor.RatingCount)));
        return links
            .Where(link => byId.ContainsKey(link.DoctorId))
            .ToLookup(link => link.ClinicId.ToString(), link => byId[link.DoctorId]);
    }

    private static BsonDocument IsAfter(SearchCursor cursor) => new("$or", new BsonArray
    {
        new BsonDocument(DistanceKm, new BsonDocument("$gt", cursor.DistanceKm)),
        new BsonDocument { [DistanceKm] = cursor.DistanceKm, ["_id"] = new BsonDocument("$gt", ObjectId.Parse(cursor.ClinicId)) },
    });

    private static BsonDocumentPipelineStageDefinition<ClinicDocument, BsonDocument> Near(
        Location centre, FilterDefinition<ClinicDocument> filter, double? mostKm)
    {
        var stage = new BsonDocument
        {
            ["near"] = GeoJson.Point(GeoJson.Geographic(centre.Longitude, centre.Latitude)).ToBsonDocument(),
            ["key"] = "location",
            ["query"] = filter.Render(new(BsonSerializer.LookupSerializer<ClinicDocument>(), BsonSerializer.SerializerRegistry)),
            ["distanceField"] = DistanceKm,
            ["distanceMultiplier"] = KmPerMetre,
            ["spherical"] = true,
        };
        if (mostKm is { } km)
        {
            stage["maxDistance"] = km / KmPerMetre;
        }

        return new BsonDocumentPipelineStageDefinition<ClinicDocument, BsonDocument>(new BsonDocument("$geoNear", stage));
    }
}
