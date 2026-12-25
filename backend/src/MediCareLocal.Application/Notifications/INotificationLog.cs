namespace MediCareLocal.Application.Notifications;

public enum NotificationStatus
{
    Sending,
    Retrying,
    Sent,

    /// <summary>The provider said that it arrived.</summary>
    Delivered,
    Failed,
    Skipped,
}

public enum ClaimOutcome
{
    /// <summary>This worker must send the message now.</summary>
    Claimed,

    /// <summary>It is finished: sent, refused or skipped.</summary>
    Finished,

    /// <summary>It failed before, and this try has already been used.</summary>
    RetryLater,

    /// <summary>Another worker is sending it, or crashed while doing so. Look again later.</summary>
    Busy,

    /// <summary>Workers crashed on it until no try was left.</summary>
    GaveUp,
}

/// <param name="Outcome">What this worker must do.</param>
/// <param name="Try">The number of this try, from 1. Only when claimed.</param>
public sealed record NotificationClaim(ClaimOutcome Outcome, int Try = 0);

/// <summary>
/// The stored record of every message. It has ids only, and no name, address or text. It also
/// makes sure that two workers never send the same message at the same time.
/// </summary>
public interface INotificationLog
{
    /// <summary>
    /// Whether this message goes by WhatsApp or by SMS, because of what has happened with it before. Nothing when it
    /// was not tried yet. A consent that changes between two tries must not send it through both.
    /// </summary>
    Task<NotificationChannel?> FindPhoneChannelAsync(string eventId, Recipient recipient, CancellationToken cancellationToken);

    /// <param name="eventId">The event that the message is about.</param>
    /// <param name="notification">The message to send.</param>
    /// <param name="retry">How often the event was tried again. 0 the first time.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<NotificationClaim> ClaimAsync(
        string eventId, PlannedNotification notification, int retry, CancellationToken cancellationToken);

    /// <summary>Saves how a claimed try ended. Does nothing when another worker has taken over since.</summary>
    Task FinishAsync(
        string eventId,
        PlannedNotification notification,
        NotificationClaim claim,
        NotificationStatus status,
        SendResult result,
        CancellationToken cancellationToken);

    /// <summary>Records why there is no message. A message that was sent before stays as it is.</summary>
    Task SkipAsync(string eventId, PlannedNotification notification, CancellationToken cancellationToken);
}
