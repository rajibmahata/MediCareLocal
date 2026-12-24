namespace MediCareLocal.Application.Notifications;

public enum NotificationChannel
{
    Whatsapp,
    Sms,
    Email,
}

/// <summary>
/// Sends one message through one channel. There is one sender for each channel. Only the worker
/// uses it, after the outbox. The one exception is the login code, which must arrive in seconds.
/// </summary>
public interface INotificationSender
{
    NotificationChannel Channel { get; }

    Task<SendResult> SendAsync(OutgoingMessage message, CancellationToken cancellationToken);
}
