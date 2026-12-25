namespace MediCareLocal.Domain.Auth;

/// <summary>
/// Stops a person from flooding a phone with messages: 3 codes in any 15 minutes. Other limits for one person use
/// it with numbers of their own.
/// </summary>
public sealed class OtpSendLimit(string phoneHash, IEnumerable<DateTime> sentAt, int most, TimeSpan window)
{
    public const int MaxSends = 3;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly List<DateTime> _sentAt = [.. sentAt.Order()];

    public OtpSendLimit(string phoneHash, IEnumerable<DateTime> sentAt)
        : this(phoneHash, sentAt, MaxSends, Window)
    {
    }

    public string PhoneHash { get; } = phoneHash;

    /// <summary>When nothing of this counts any more.</summary>
    public DateTime EndsAt => _sentAt[^1] + window;

    public IReadOnlyList<DateTime> SentAt => _sentAt;

    /// <summary>Counts one more code, or says how long to wait before the next one.</summary>
    public bool TrySend(DateTime now, out TimeSpan wait)
    {
        _sentAt.RemoveAll(sent => sent <= now - window);
        if (_sentAt.Count >= most)
        {
            wait = _sentAt[0] + window - now;
            return false;
        }

        _sentAt.Add(now);
        wait = TimeSpan.Zero;
        return true;
    }
}
