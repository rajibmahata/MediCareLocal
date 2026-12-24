namespace MediCareLocal.Domain.Auth;

public enum StaffLinkPurpose
{
    Invitation,
    PasswordReset,
}

/// <summary>A link that sets the password of a staff user. It works once.</summary>
public sealed class StaffLink(string id, StaffLinkPurpose purpose, string? staffUserId, DateTime expiresAt, DateTime? usedAt)
{
    public static readonly TimeSpan InvitationValidFor = TimeSpan.FromHours(72);
    public static readonly TimeSpan PasswordResetValidFor = TimeSpan.FromHours(1);

    public string Id { get; } = id;

    public StaffLinkPurpose Purpose { get; } = purpose;

    /// <summary>
    /// Empty when a reset was asked for an email that nobody has. That request is saved like any
    /// other, so that its answer and its response time tell nothing.
    /// </summary>
    public string? StaffUserId { get; } = staffUserId;

    public DateTime ExpiresAt { get; } = expiresAt;

    public DateTime? UsedAt { get; private set; } = usedAt;

    public static StaffLink ForInvitation(string id, string staffUserId, DateTime now) =>
        new(id, StaffLinkPurpose.Invitation, staffUserId, now + InvitationValidFor, usedAt: null);

    public static StaffLink ForPasswordReset(string id, string? staffUserId, DateTime now) =>
        new(id, StaffLinkPurpose.PasswordReset, staffUserId, now + PasswordResetValidFor, usedAt: null);

    public bool IsOpen(DateTime now) => UsedAt is null && now < ExpiresAt;
}
