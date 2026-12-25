using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Auth;

internal sealed class OtpRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IOtpRepository
{
    private readonly IMongoCollection<OtpChallengeDocument> _challenges =
        database.GetCollection<OtpChallengeDocument>(OtpChallengeDocument.Collection);

    private readonly IMongoCollection<OtpSendLimitDocument> _limits =
        database.GetCollection<OtpSendLimitDocument>(OtpSendLimitDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Task<OtpSendLimit> GetSendLimitAsync(string phoneHash, CancellationToken cancellationToken) =>
        GetSendLimitAsync(phoneHash, OtpSendLimit.MaxSends, OtpSendLimit.Window, cancellationToken);

    public async Task<OtpSendLimit> GetSendLimitAsync(string hash, int most, TimeSpan window, CancellationToken cancellationToken)
    {
        var stored = await _limits.Find(session.ForRead(), limit => limit.Id == hash).FirstOrDefaultAsync(cancellationToken);
        return new OtpSendLimit(hash, stored?.SentAt ?? [], most, window);
    }

    public Task SaveSendLimitAsync(OtpSendLimit limit, CancellationToken cancellationToken) =>
        _limits.UpdateOneAsync(
            session.ForWrite(),
            stored => stored.Id == limit.PhoneHash,
            Builders<OtpSendLimitDocument>.Update
                .Set(stored => stored.SentAt, limit.SentAt)
                .Set(stored => stored.ExpiresAt, limit.EndsAt)
                .Set(stored => stored.UpdatedAt, Now)
                .SetOnInsert(stored => stored.CreatedAt, Now)
                .SetOnInsert(stored => stored.SchemaVersion, 1),
            new UpdateOptions { IsUpsert = true },
            cancellationToken);

    public Task AddAsync(OtpChallenge challenge, CancellationToken cancellationToken) =>
        _challenges.InsertOneAsync(
            session.ForWrite(),
            new OtpChallengeDocument
            {
                Id = ObjectId.Parse(challenge.Id),
                PhoneEncrypted = challenge.PhoneEncrypted,
                CodeHash = challenge.CodeHash,
                Attempts = challenge.Attempts,
                ExpiresAt = challenge.ExpiresAt,
                CreatedAt = Now,
                UpdatedAt = Now,
            },
            cancellationToken: cancellationToken);

    public async Task<OtpChallenge?> FindAsync(string challengeId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(challengeId, out var id))
        {
            return null;
        }

        var stored = await _challenges.Find(session.ForRead(), challenge => challenge.Id == id).FirstOrDefaultAsync(cancellationToken);
        return stored is null
            ? null
            : new OtpChallenge(
                stored.Id.ToString(), stored.PhoneEncrypted, stored.CodeHash, stored.ExpiresAt, stored.Attempts, stored.ConfirmedAt, stored.UsedAt);
    }

    public Task SaveAsync(OtpChallenge challenge, CancellationToken cancellationToken) =>
        _challenges.UpdateOneAsync(
            session.ForWrite(),
            stored => stored.Id == ObjectId.Parse(challenge.Id),
            Builders<OtpChallengeDocument>.Update
                .Set(stored => stored.Attempts, challenge.Attempts)
                .Set(stored => stored.ConfirmedAt, challenge.ConfirmedAt)
                .Set(stored => stored.UsedAt, challenge.UsedAt)
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);
}

internal sealed class OtpChallengeDocument
{
    public const string Collection = "otpChallenges";

    public ObjectId Id { get; init; }

    public required string PhoneEncrypted { get; init; }

    public required string CodeHash { get; init; }

    public required int Attempts { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public DateTime? ConfirmedAt { get; init; }

    public DateTime? UsedAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

internal sealed class OtpSendLimitDocument
{
    public const string Collection = "otpSendLimits";

    /// <summary>The hash of the phone.</summary>
    public required string Id { get; init; }

    public required IReadOnlyList<DateTime> SentAt { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
