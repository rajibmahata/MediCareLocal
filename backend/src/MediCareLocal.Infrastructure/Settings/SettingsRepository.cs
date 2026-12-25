using MediCareLocal.Application.Settings;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Settings;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Settings;

/// <summary>One document for each setting that somebody has changed. The others have their default.</summary>
internal sealed class SettingsRepository(IMongoDatabase database, MongoSession session, TimeProvider time)
    : ISettings, ISettingsRepository
{
    private const string HoldMinutes = "booking.holdMinutes";
    private const string MaxUpcomingBookings = "booking.maxUpcoming";
    private const string HideLimit = "reviews.hideLimit";
    private const string Locales = "app.locales";

    private static readonly FilterDefinition<SettingDocument> Known =
        Builders<SettingDocument>.Filter.In(setting => setting.Id, ToValues(new PlatformSettings()).Keys);

    private readonly IMongoCollection<SettingDocument> _settings = database.GetCollection<SettingDocument>(SettingDocument.Collection);

    public Task<PlatformSettings> ReadAsync(CancellationToken cancellationToken) =>
        ToSettingsAsync(_settings.Find(Known), cancellationToken);

    public Task<PlatformSettings> FindAsync(CancellationToken cancellationToken) =>
        ToSettingsAsync(_settings.Find(session.ForRead(), Known), cancellationToken);

    public async Task<IReadOnlyList<string>> SaveAsync(
        PlatformSettings before, PlatformSettings after, string updatedBy, CancellationToken cancellationToken)
    {
        var old = ToValues(before);
        var changed = ToValues(after).Where(setting => old[setting.Key] != setting.Value).ToList();
        var now = time.GetUtcNow().UtcDateTime;
        foreach (var (key, value) in changed)
        {
            await _settings.UpdateOneAsync(
                session.ForWrite(),
                setting => setting.Id == key,
                Builders<SettingDocument>.Update
                    .Set(setting => setting.Value, value)
                    .Set(setting => setting.UpdatedBy, ObjectId.Parse(updatedBy))
                    .Set(setting => setting.UpdatedAt, now)
                    .SetOnInsert(setting => setting.CreatedAt, now)
                    .SetOnInsert(setting => setting.SchemaVersion, 1),
                new UpdateOptions { IsUpsert = true },
                cancellationToken);
        }

        return [.. changed.Select(setting => setting.Key)];
    }

    private static Dictionary<string, BsonValue> ToValues(PlatformSettings settings) => new()
    {
        [HoldMinutes] = settings.HoldMinutes,
        [HideLimit] = settings.HideLimit,
        [MaxUpcomingBookings] = settings.MaxUpcomingBookings,
        [Locales] = new BsonArray(settings.Locales.Select(locale => locale.ToString().ToLowerInvariant())),
    };

    private static async Task<PlatformSettings> ToSettingsAsync(
        IFindFluent<SettingDocument, SettingDocument> query, CancellationToken cancellationToken)
    {
        var values = ToValues(new PlatformSettings());
        foreach (var setting in await query.Limit(values.Count).ToListAsync(cancellationToken))
        {
            values[setting.Id] = setting.Value;
        }

        return new PlatformSettings
        {
            HoldMinutes = values[HoldMinutes].AsInt32,
            HideLimit = values[HideLimit].AsInt32,
            MaxUpcomingBookings = values[MaxUpcomingBookings].AsInt32,
            Locales = [.. values[Locales].AsBsonArray.Select(locale => Enum.Parse<Locale>(locale.AsString, ignoreCase: true))],
        };
    }
}

internal sealed class SettingDocument
{
    public const string Collection = "settings";

    public required string Id { get; init; }

    public required BsonValue Value { get; init; }

    public required ObjectId UpdatedBy { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
