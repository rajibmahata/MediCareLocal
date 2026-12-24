namespace MediCareLocal.Domain.Auth;

/// <summary>One code that was sent to one phone. It works once, for 5 minutes and for 5 tries.</summary>
public sealed class OtpChallenge(
    string id, string phoneEncrypted, string codeHash, DateTime expiresAt, int attempts, DateTime? confirmedAt, DateTime? usedAt)
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan ValidFor = TimeSpan.FromMinutes(5);

    public string Id { get; } = id;

    public string PhoneEncrypted { get; } = phoneEncrypted;

    public string CodeHash { get; } = codeHash;

    public DateTime ExpiresAt { get; } = expiresAt;

    /// <summary>The number of wrong codes.</summary>
    public int Attempts { get; private set; } = attempts;

    /// <summary>When the right code came without the profile that a first login needs.</summary>
    public DateTime? ConfirmedAt { get; private set; } = confirmedAt;

    public DateTime? UsedAt { get; private set; } = usedAt;

    public static OtpChallenge Start(string id, string phoneEncrypted, string codeHash, DateTime now) =>
        new(id, phoneEncrypted, codeHash, now + ValidFor, attempts: 0, confirmedAt: null, usedAt: null);

    public bool IsOpen(DateTime now) => UsedAt is null && Attempts < MaxAttempts && now < ExpiresAt;

    public void CountWrongCode() => Attempts++;

    /// <summary>The code was right, and it can be sent once more together with the profile.</summary>
    public void Confirm(DateTime now) => ConfirmedAt = now;

    public void Use(DateTime now)
    {
        if (!IsOpen(now))
        {
            throw new InvalidOperationException("This code can no longer be used.");
        }

        UsedAt = now;
    }
}
