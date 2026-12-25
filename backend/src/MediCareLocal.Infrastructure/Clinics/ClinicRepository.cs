using System.Globalization;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Search;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.Infrastructure.Clinics;

internal sealed class ClinicRepository(IMongoDatabase database, MongoSession session, TenantFilter tenant, TimeProvider time)
    : IClinicRepository
{
    private const string TimeFormat = "HH:mm";

    private static readonly TenantFields<ClinicDocument> Owners = new() { Clinic = clinic => clinic.Id };

    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);

    // An admin or the worker has no own clinic. Without this check they would get any clinic.
    private FilterDefinition<ClinicDocument> Own => tenant.HasOwner
        ? tenant.Of(Owners)
        : throw new InvalidOperationException("This caller has no clinic.");

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Task AddAsync(Clinic clinic, CancellationToken cancellationToken)
    {
        var now = Now;
        var profile = clinic.Profile;
        return _clinics.InsertOneAsync(
            session.ForWrite(),
            new ClinicDocument
            {
                Id = ObjectId.Parse(clinic.Id),
                Name = profile.Name,
                Slug = clinic.Slug,
                Email = clinic.Email,
                Phone = profile.Phone,
                Address = profile.Address,
                PinCode = profile.PinCode,
                Location = ToPoint(profile.Location),
                PinDistanceKm = clinic.PinDistanceKm,
                ServiceRadiusKm = profile.ServiceRadiusKm,
                OpeningHours = ToParts(profile.OpeningHours),
                Languages = profile.Languages,
                Facilities = profile.Facilities,
                RegistrationNumber = profile.RegistrationNumber,
                Status = clinic.Status,
                StatusReason = clinic.StatusReason,
                SubmittedAt = clinic.SubmittedAt,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public async Task<Clinic?> FindOwnAsync(CancellationToken cancellationToken) =>
        ToClinic(await _clinics.Find(session.ForRead(), Own).FirstOrDefaultAsync(cancellationToken));

    public async Task<Clinic?> ReadOwnAsync(CancellationToken cancellationToken) =>
        ToClinic(await _clinics.Find(Own).FirstOrDefaultAsync(cancellationToken));

    public async Task<Clinic?> FindAsync(string id, CancellationToken cancellationToken) =>
        ObjectId.TryParse(id, out var clinicId)
            ? ToClinic(await _clinics.Find(session.ForRead(), WithId(clinicId)).FirstOrDefaultAsync(cancellationToken))
            : null;

    public async Task<Clinic?> ReadAsync(string id, CancellationToken cancellationToken) =>
        ObjectId.TryParse(id, out var clinicId)
            ? ToClinic(await _clinics.Find(WithId(clinicId)).FirstOrDefaultAsync(cancellationToken))
            : null;

    public Task SaveAsync(Clinic clinic, CancellationToken cancellationToken)
    {
        var profile = clinic.Profile;
        var decision = clinic.LastDecision;
        return _clinics.UpdateOneAsync(
            session.ForWrite(),
            WithId(ObjectId.Parse(clinic.Id)),
            Builders<ClinicDocument>.Update
                .Set(stored => stored.Name, profile.Name)
                .Set(stored => stored.Slug, clinic.Slug)
                .Set(stored => stored.Phone, profile.Phone)
                .Set(stored => stored.Address, profile.Address)
                .Set(stored => stored.PinCode, profile.PinCode)
                .Set(stored => stored.Location, ToPoint(profile.Location))
                .Set(stored => stored.PinDistanceKm, clinic.PinDistanceKm)
                .Set(stored => stored.ServiceRadiusKm, profile.ServiceRadiusKm)
                .Set(stored => stored.OpeningHours, ToParts(profile.OpeningHours))
                .Set(stored => stored.Languages, profile.Languages)
                .Set(stored => stored.Facilities, profile.Facilities)
                .Set(stored => stored.RegistrationNumber, profile.RegistrationNumber)
                .Set(stored => stored.Status, clinic.Status)
                .Set(stored => stored.StatusReason, clinic.StatusReason)
                .Set(stored => stored.SubmittedAt, clinic.SubmittedAt)
                .Set(stored => stored.DecisionId, decision is null ? null : ObjectId.Parse(decision.Id))
                .Set(stored => stored.Decision, decision?.Action)
                .Set(stored => stored.DecidedBy, decision is null ? null : ObjectId.Parse(decision.By))
                .Set(stored => stored.DecidedAt, decision?.At)
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);
    }

    // A clinic reaches only itself. Admins and the worker reach every clinic.
    private FilterDefinition<ClinicDocument> WithId(ObjectId id) =>
        Builders<ClinicDocument>.Filter.And(Builders<ClinicDocument>.Filter.Eq(stored => stored.Id, id), tenant.Of(Owners));

    private static Clinic? ToClinic(ClinicDocument? stored) => stored is null
        ? null
        : new Clinic(
            stored.Id.ToString(),
            stored.Slug,
            stored.Email,
            new ClinicProfile
            {
                Name = stored.Name,
                Phone = stored.Phone,
                Address = stored.Address,
                PinCode = stored.PinCode,
                Location = ToLocation(stored.Location.Coordinates),
                ServiceRadiusKm = stored.ServiceRadiusKm,
                RegistrationNumber = stored.RegistrationNumber,
                OpeningHours = ToOpeningHours(stored.OpeningHours),
                Languages = stored.Languages,
                Facilities = stored.Facilities,
            },
            stored.PinDistanceKm,
            stored.Status,
            stored.StatusReason,
            ToDecision(stored),
            stored.SubmittedAt);

    private static ClinicDecision? ToDecision(ClinicDocument stored) =>
        stored is { DecisionId: { } id, Decision: { } action, DecidedBy: { } by, DecidedAt: { } at }
            ? new ClinicDecision(id.ToString(), action, by.ToString(), at)
            : null;

    internal static Location ToLocation(GeoJson2DGeographicCoordinates point) =>
        Location.InIndia(point.Latitude, point.Longitude)
        ?? throw new InvalidOperationException("A stored clinic is not in India.");

    private static GeoJsonPoint<GeoJson2DGeographicCoordinates> ToPoint(Location location) =>
        GeoJson.Point(GeoJson.Geographic(location.Longitude, location.Latitude));

    internal static IReadOnlyList<OpeningHours> ToOpeningHours(IReadOnlyList<OpeningHoursPart> parts) =>
        [.. parts.Select(part => new OpeningHours(part.Weekday, ToTime(part.Opens), ToTime(part.Closes)))];

    private static OpeningHoursPart[] ToParts(IReadOnlyList<OpeningHours> openingHours) =>
        [.. openingHours.Select(hours => new OpeningHoursPart(hours.Weekday, ToText(hours.Opens), ToText(hours.Closes)))];

    private static string ToText(TimeOnly time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static TimeOnly ToTime(string text) => TimeOnly.ParseExact(text, TimeFormat, CultureInfo.InvariantCulture);
}
