namespace MediCareLocal.Application.Notifications;

/// <summary>The numbers of <c>docs/NOTIFICATIONS.md</c>, section 4.</summary>
public static class NotificationRules
{
    /// <summary>The wait before each new try. After the last one the event goes to the dead letter queue.</summary>
    public static readonly IReadOnlyList<TimeSpan> RetryDelays =
    [
        TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10), TimeSpan.FromHours(1), TimeSpan.FromHours(6),
    ];

    /// <summary>The first try, and one after each delay.</summary>
    public static readonly int MaxTries = RetryDelays.Count + 1;

    /// <summary>A WhatsApp message that has not arrived after this time is followed by an SMS (section 1).</summary>
    public static readonly TimeSpan DeliverWhatsappWithin = TimeSpan.FromMinutes(2);

    /// <summary>One call to the provider. Well below <see cref="LostAfter"/>, so that a slow send is not sent again.</summary>
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

    /// <summary>A message that is still SENDING after this time belongs to a worker that crashed.</summary>
    public static readonly TimeSpan LostAfter = TimeSpan.FromMinutes(2);

    /// <summary>WhatsApp has one try, because after it an SMS is faster than waiting.</summary>
    public static int MaxTriesOf(NotificationChannel channel) => channel == NotificationChannel.Whatsapp ? 1 : MaxTries;
}
