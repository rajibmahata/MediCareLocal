namespace MediCareLocal.Domain.Auth;

/// <summary>Whose session it is. The ids of patients and staff users are in two collections.</summary>
public enum UserType
{
    Patient,
    Staff,
}

/// <summary>
/// Gets one new access token, and is then replaced by the next refresh token of its family. One
/// login starts one family, so a family is one session on one device.
/// </summary>
public sealed class RefreshToken(
    string id, string familyId, UserType userType, string userId, string tokenHash, DateTime expiresAt, DateTime? usedAt, DateTime? revokedAt)
{
    public static readonly TimeSpan ValidFor = TimeSpan.FromDays(7);

    public string Id { get; } = id;

    public string FamilyId { get; } = familyId;

    public UserType UserType { get; } = userType;

    public string UserId { get; } = userId;

    /// <summary>The token itself is stored nowhere.</summary>
    public string TokenHash { get; } = tokenHash;

    public DateTime ExpiresAt { get; } = expiresAt;

    /// <summary>From here on the next token of the family counts.</summary>
    public DateTime? UsedAt { get; } = usedAt;

    /// <summary>The whole family has ended.</summary>
    public DateTime? RevokedAt { get; } = revokedAt;

    /// <summary>
    /// Two people have this token: the browser that it was given to, and somebody who copied it.
    /// Nobody can say which of them is the thief, so the family must end.
    /// </summary>
    public bool WasUsed => UsedAt is not null;

    public static RefreshToken Create(string id, string familyId, UserType userType, string userId, string tokenHash, DateTime now) =>
        new(id, familyId, userType, userId, tokenHash, now + ValidFor, usedAt: null, revokedAt: null);

    public bool HasEnded(DateTime now) => RevokedAt is not null || now >= ExpiresAt;
}
