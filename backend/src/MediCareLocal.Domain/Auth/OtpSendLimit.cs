namespace MediCareLocal.Domain.Auth;

/// <summary>Stops a person from flooding a phone with messages: 3 codes in any 15 minutes.</summary>
public sealed class OtpSendLimit(string phoneHash, IEnumerable<DateTime> sentAt)
{
    public const int MaxSends = 3;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly List<DateTime> _sentAt = [.. sentAt.Order()];

    public string PhoneHash { get; } = phoneHash;

    public IReadOnlyList<DateTime> SentAt => _sentAt;

    /// <summary>Counts one more code, or says how long to wait before the next one.</summary>
    public bool TrySend(DateTime now, out TimeSpan wait)
    {
        _sentAt.RemoveAll(sent => sent <= now - Window);
        if (_sentAt.Count >= MaxSends)
        {
            wait = _sentAt[0] + Window - now;
            return false;
        }

        _sentAt.Add(now);
        wait = TimeSpan.Zero;
        return true;
    }
}
