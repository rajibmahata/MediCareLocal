using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Auth;

internal sealed class StaffUserRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IStaffUserRepository
{
    // Far more than the platform has. It keeps the query small.
    private const int MostApprovers = 100;
    private const int MostAdmins = 500;

    private readonly IMongoCollection<StaffUserDocument> _staff = database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Task<StaffUser?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.Email, email), cancellationToken);

    public async Task<StaffUser?> FindAsync(string id, CancellationToken cancellationToken) =>
        ObjectId.TryParse(id, out var userId)
            ? await FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.Id, userId), cancellationToken)
            : null;

    public Task<StaffUser?> FindOfDoctorAsync(string doctorId, CancellationToken cancellationToken) =>
        FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.DoctorId, ObjectId.Parse(doctorId)), cancellationToken);

    public Task<StaffUser?> FindRootAdminAsync(CancellationToken cancellationToken) =>
        FindOneAsync(Builders<StaffUserDocument>.Filter.Eq(user => user.Role, UserRole.RootAdmin), cancellationToken);

    public async Task<IReadOnlyList<StaffUser>> FindRootAdminsAsync(CancellationToken cancellationToken)
    {
        var found = await _staff.Find(session.ForRead(), user => user.Role == UserRole.RootAdmin)
            .SortBy(user => user.Id)
            .Limit(MostAdmins)
            .ToListAsync(cancellationToken);
        return [.. found.Select(ToUser)];
    }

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
                .Set(stored => stored.Permissions, user.Scope.Permissions)
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);

    public Task RemoveAsync(StaffUser user, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(user.Id);
        return _staff.DeleteOneAsync(
            session.ForWrite(), stored => stored.Id == id && stored.PasswordHash == null, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<StaffUser>> ReadAdminsAsync(CancellationToken cancellationToken)
    {
        var found = await _staff.Find(user => user.Role == UserRole.RootAdmin || user.Role == UserRole.Admin)
            .SortByDescending(user => user.Role)
            .ThenBy(user => user.Email)
            .Limit(MostAdmins)
            .ToListAsync(cancellationToken);
        return [.. found.Select(ToUser)];
    }

    public async Task<IReadOnlyList<StaffContact>> ReadApproversAsync(CancellationToken cancellationToken)
    {
        var filter = Builders<StaffUserDocument>.Filter;
        var approvers = await _staff
            .Find(filter.And(
                filter.Or(
                    filter.Eq(user => user.Role, UserRole.RootAdmin),
                    filter.And(
                        filter.Eq(user => user.Role, UserRole.Admin),
                        filter.AnyEq(user => user.Permissions, AdminPermissions.Approve))),
                filter.Ne(user => user.PasswordHash, null),
                filter.Ne(user => user.Status, StaffStatus.Suspended)))
            .SortBy(user => user.Id)
            .Limit(MostApprovers)
            .Project(user => new { user.Id, user.Email })
            .ToListAsync(cancellationToken);
        return [.. approvers.Select(user => new StaffContact(user.Id.ToString(), user.Email))];
    }

    public Task<bool> HasAcceptedInvitationAsync(string email, string clinicId, CancellationToken cancellationToken)
    {
        var clinic = ObjectId.Parse(clinicId);
        return _staff.Find(user => user.Email == email && user.ClinicId == clinic && user.PasswordHash != null).AnyAsync(cancellationToken);
    }

    public async Task<StaffContact?> ReadAcceptedDoctorAsync(string doctorId, CancellationToken cancellationToken)
    {
        var doctor = ObjectId.Parse(doctorId);
        var login = await _staff.Find(user => user.DoctorId == doctor && user.PasswordHash != null)
            .Project(user => new { user.Id, user.Email })
            .FirstOrDefaultAsync(cancellationToken);
        return login is null ? null : new StaffContact(login.Id.ToString(), login.Email);
    }

    private async Task<StaffUser?> FindOneAsync(FilterDefinition<StaffUserDocument> filter, CancellationToken cancellationToken)
    {
        var stored = await _staff.Find(session.ForRead(), filter).FirstOrDefaultAsync(cancellationToken);
        return stored is null ? null : ToUser(stored);
    }

    private static StaffUser ToUser(StaffUserDocument stored) => new(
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
