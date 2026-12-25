using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Notifications;

public enum RecipientType
{
    Patient,
    Doctor,
    Clinic,
    Admin,
}

/// <summary>One event tells one recipient something once through each channel.</summary>
public sealed record Recipient(RecipientType Type, string Id);

/// <summary>What one recipient gets through one channel: a message, or a reason why there is none.</summary>
public sealed class PlannedNotification
{
    private PlannedNotification(Recipient recipient, NotificationChannel channel)
    {
        Recipient = recipient;
        Channel = channel;
    }

    public Recipient Recipient { get; }

    public NotificationChannel Channel { get; }

    public OutgoingMessage? Message { get; private init; }

    public int TemplateVersion { get; private init; }

    public string? SkipReason { get; private init; }

    public static PlannedNotification Send(
        Recipient recipient, NotificationChannel channel, OutgoingMessage message, int templateVersion) =>
        new(recipient, channel) { Message = message, TemplateVersion = templateVersion };

    /// <param name="recipient">Who gets nothing.</param>
    /// <param name="channel">The channel that is not used.</param>
    /// <param name="reason">A code such as <c>PERSON_ERASED</c> or <c>BOOKING_CHANGED</c>.</param>
    public static PlannedNotification Skip(Recipient recipient, NotificationChannel channel, string reason) =>
        new(recipient, channel) { SkipReason = SafeText.Constant(reason) };

    /// <summary>The same through another channel. WhatsApp and SMS share the phone number and the text.</summary>
    public PlannedNotification Through(NotificationChannel channel) =>
        new(Recipient, channel) { Message = Message, TemplateVersion = TemplateVersion, SkipReason = SkipReason };
}
