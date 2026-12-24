using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Auth;

internal sealed class StaffUserRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IStaffUserRepository
{
    private readonly IMongoCollection<StaffUserDocument> _staff = database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Task<StaffUser?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.Email, email), cancellationToken);

    public Task<StaffUser?> FindAsync(string id, CancellationToken cancellationToken) =>
        FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.Id, ObjectId.Parse(id)), cancellationToken);

    public Task<StaffUser?> FindOfDoctorAsync(string doctorId, CancellationToken cancellationToken) =>
        FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.DoctorId, ObjectId.Parse(doctorId)), cancellationToken);

    public Task<StaffUser?> FindRootAdminAsync(CancellationToken cancellationToken) =>
        FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.Role, UserRole.RootAdmin), cancellationToken);

    public Task AddAsync(StaffUser user, CancellationToken cancellationToken)
    {
        var now = Now;
        return _staff.InsertOneAsync(
            session.ForWrite(),
            new StaffUserDocument
            {
                Id = ObjectId.Parse(user.Id),
                Email = user.Email,
                PasswordHash = user.PasswordHash,
                Role = user.Role,
                ClinicId = ToObjectId(user.Scope.ClinicId),
                DoctorId = ToObjectId(user.Scope.DoctorId),
                Permissions = user.Scope.Permissions,
                TotpSecret = user.TotpSecret,
                TotpConfirmedAt = user.TotpConfirmedAt,
                TotpLastStep = user.TotpLastStep,
                FailedLogins = user.FailedLogins,
                LockedUntil = user.LockedUntil,
                Status = user.Status,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public Task SaveAsync(StaffUser user, CancellationToken cancellationToken) =>
        _staff.UpdateOneAsync(
            session.ForWrite(),
            stored => stored.Id == ObjectId.Parse(user.Id),
            Builders<StaffUserDocument>.Update
                .Set(stored => stored.Email, user.Email)
                .Set(stored => stored.PasswordHash, user.PasswordHash)
                .Set(stored => stored.TotpSecret, user.TotpSecret)
                .Set(stored => stored.TotpConfirmedAt, user.TotpConfirmedAt)
                .Set(stored => stored.TotpLastStep, user.TotpLastStep)
                .Set(stored => stored.FailedLogins, user.FailedLogins)
                .Set(stored => stored.LockedUntil, user.LockedUntil)
                .Set(stored => stored.Status, user.Status)
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);

    private async Task<StaffUser?> FindOneAsync(FilterDefinition<StaffUserDocument> filter, CancellationToken cancellationToken)
    {
        var stored = await _staff.Find(session.ForRead(), filter).FirstOrDefaultAsync(cancellationToken);
        return stored is null
            ? null
            : new StaffUser(
                stored.Id.ToString(),
                stored.Email,
                stored.Role,
                new StaffScope(stored.ClinicId?.ToString(), stored.DoctorId?.ToString(), stored.Permissions),
                stored.PasswordHash,
                stored.TotpSecret,
                stored.TotpConfirmedAt,
                stored.TotpLastStep,
                stored.FailedLogins,
                stored.LockedUntil,
                stored.Status);
    }

    private static ObjectId? ToObjectId(string? id) => id is null ? null : ObjectId.Parse(id);
}

internal sealed class StaffUserDocument
{
    public const string Collection = "staffUsers";

    public ObjectId Id { get; init; }

    public required string Email { get; init; }

    public string? PasswordHash { get; init; }

    public required UserRole Role { get; init; }

    public ObjectId? ClinicId { get; init; }

    public ObjectId? DoctorId { get; init; }

    public required IReadOnlyList<string> Permissions { get; init; }

    public string? TotpSecret { get; init; }

    public DateTime? TotpConfirmedAt { get; init; }

    public long TotpLastStep { get; init; }

    public int FailedLogins { get; init; }

    public DateTime? LockedUntil { get; init; }

    /// <summary>Accounts from before this field are active.</summary>
    public StaffStatus Status { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
