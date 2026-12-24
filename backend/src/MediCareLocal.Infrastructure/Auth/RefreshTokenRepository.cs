using System.Linq.Expressions;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Auth;

internal sealed class RefreshTokenRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IRefreshTokenRepository
{
    private readonly IMongoCollection<RefreshTokenDocument> _tokens =
        database.GetCollection<RefreshTokenDocument>(RefreshTokenDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Task AddAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        var now = Now;
        return _tokens.InsertOneAsync(
            session.ForWrite(),
            new RefreshTokenDocument
            {
                Id = ObjectId.Parse(token.Id),
                FamilyId = ObjectId.Parse(token.FamilyId),
                UserType = token.UserType,
                UserId = ObjectId.Parse(token.UserId),
                TokenHash = token.TokenHash,
                ExpiresAt = token.ExpiresAt,
                UsedAt = token.UsedAt,
                RevokedAt = token.RevokedAt,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public async Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        var stored = await _tokens.Find(session.ForRead(), token => token.TokenHash == tokenHash).FirstOrDefaultAsync(cancellationToken);
        return stored is null
            ? null
            : new RefreshToken(
                stored.Id.ToString(),
                stored.FamilyId.ToString(),
                stored.UserType,
                stored.UserId.ToString(),
                stored.TokenHash,
                stored.ExpiresAt,
                stored.UsedAt,
                stored.RevokedAt);
    }

    public Task MarkUsedAsync(string id, CancellationToken cancellationToken)
    {
        var now = Now;
        var tokenId = ObjectId.Parse(id);
        return _tokens.UpdateOneAsync(
            session.ForWrite(),
            token => token.Id == tokenId,
            Builders<RefreshTokenDocument>.Update.Set(token => token.UsedAt, now).Set(token => token.UpdatedAt, now),
            cancellationToken: cancellationToken);
    }

    public Task<bool> EndFamilyAsync(string familyId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(familyId);
        return EndAsync(token => token.FamilyId == id && token.RevokedAt == null, cancellationToken);
    }

    public Task<bool> EndAllAsync(UserType userType, string userId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(userId);
        return EndAsync(token => token.UserId == id && token.UserType == userType && token.RevokedAt == null, cancellationToken);
    }

    private async Task<bool> EndAsync(Expression<Func<RefreshTokenDocument, bool>> which, CancellationToken cancellationToken)
    {
        var now = Now;
        var ended = await _tokens.UpdateManyAsync(
            session.ForRead(),
            which,
            Builders<RefreshTokenDocument>.Update.Set(token => token.RevokedAt, now).Set(token => token.UpdatedAt, now),
            cancellationToken: cancellationToken);
        if (ended.ModifiedCount == 0)
        {
            return false;
        }

        // Only now something was written that needs an audit record.
        session.ForWrite();
        return true;
    }
}

internal sealed class RefreshTokenDocument
{
    public const string Collection = "refreshTokens";

    public ObjectId Id { get; init; }

    public required ObjectId FamilyId { get; init; }

    public required UserType UserType { get; init; }

    public required ObjectId UserId { get; init; }

    public required string TokenHash { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public DateTime? UsedAt { get; init; }

    public DateTime? RevokedAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
