using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Auth;

internal sealed class StaffLinkRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IStaffLinkRepository
{
    private readonly IMongoCollection<StaffLinkDocument> _links = database.GetCollection<StaffLinkDocument>(StaffLinkDocument.Collection);
    private readonly IMongoCollection<StaffUserDocument> _staff = database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Task AddAsync(StaffLink link, CancellationToken cancellationToken)
    {
        var now = Now;
        return _links.InsertOneAsync(
            session.ForWrite(),
            new StaffLinkDocument
            {
                Id = ObjectId.Parse(link.Id),
                Purpose = link.Purpose,
                StaffUserId = link.StaffUserId is null ? null : ObjectId.Parse(link.StaffUserId),
                ExpiresAt = link.ExpiresAt,
                UsedAt = link.UsedAt,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public async Task<StaffLink?> FindAsync(string id, CancellationToken cancellationToken)
    {
        var linkId = ObjectId.Parse(id);
        return ToLink(await _links.Find(session.ForRead(), link => link.Id == linkId).FirstOrDefaultAsync(cancellationToken));
    }

    public Task EndAllAsync(string staffUserId, CancellationToken cancellationToken)
    {
        var now = Now;
        var userId = ObjectId.Parse(staffUserId);
        return _links.UpdateManyAsync(
            session.ForWrite(),
            link => link.StaffUserId == userId && link.UsedAt == null,
            Builders<StaffLinkDocument>.Update.Set(link => link.UsedAt, now).Set(link => link.UpdatedAt, now),
            cancellationToken: cancellationToken);
    }

    public Task<bool> HasOpenInvitationAsync(string staffUserId, CancellationToken cancellationToken)
    {
        var now = Now;
        var userId = ObjectId.Parse(staffUserId);
        return _links.Find(
                session.ForRead(),
                link => link.StaffUserId == userId && link.Purpose == StaffLinkPurpose.Invitation && link.UsedAt == null && link.ExpiresAt > now)
            .AnyAsync(cancellationToken);
    }

    public async Task<StaffLinkRecipient?> ReadAsync(string id, CancellationToken cancellationToken)
    {
        var linkId = ObjectId.Parse(id);
        var link = ToLink(await _links.Find(stored => stored.Id == linkId).FirstOrDefaultAsync(cancellationToken));
        if (link?.StaffUserId is not { } staffUserId)
        {
            return null;
        }

        var userId = ObjectId.Parse(staffUserId);
        var user = await _staff.Find(stored => stored.Id == userId)
            .Project(stored => new { stored.Email, stored.Role })
            .FirstOrDefaultAsync(cancellationToken);
        return user is null ? null : new StaffLinkRecipient(link, user.Email, user.Role);
    }

    private static StaffLink? ToLink(StaffLinkDocument? stored) =>
        stored is null
            ? null
            : new StaffLink(stored.Id.ToString(), stored.Purpose, stored.StaffUserId?.ToString(), stored.ExpiresAt, stored.UsedAt);
}

internal sealed class StaffLinkDocument
{
    public const string Collection = "staffLinks";

    public ObjectId Id { get; init; }

    public required StaffLinkPurpose Purpose { get; init; }

    public ObjectId? StaffUserId { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public DateTime? UsedAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
