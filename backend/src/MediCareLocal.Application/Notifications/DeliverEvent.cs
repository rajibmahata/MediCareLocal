using Microsoft.Extensions.Logging;

namespace MediCareLocal.Application.Notifications;

/// <summary>An event from the queue, with ids only.</summary>
/// <param name="EventId">The id of the event itself.</param>
/// <param name="Type">Such as <c>BOOKING_CONFIRMED</c>.</param>
/// <param name="Ids">Such as <c>bookingId</c>.</param>
/// <param name="Retry">How often it was tried again. 0 the first time.</param>
public sealed record DeliverEventCommand(string EventId, string Type, IReadOnlyDictionary<string, string> Ids, int Retry);

/// <summary>What must happen with the event. The highest value of its messages counts.</summary>
public enum DeliveryOutcome
{
    /// <summary>Nothing is left to do.</summary>
    Done,

    /// <summary>It goes to the dead letter queue.</summary>
    GiveUp,

    /// <summary>Look again when another worker had time to finish. This is not a new try.</summary>
    LookAgain,

    /// <summary>Try again after the next delay.</summary>
    Retry,
}

/// <summary>Sends the messages of one event. Safe to run twice, and on two workers at once.</summary>
public sealed partial class DeliverEvent(
    IEnumerable<INotificationPlanner> planners,
    IEnumerable<INotificationSender> senders,
    INotificationLog log,
    ILogger<DeliverEvent> logger)
{
    public async Task<DeliveryOutcome> RunAsync(DeliverEventCommand command, CancellationToken cancellationToken)
    {
        if (planners.SingleOrDefault(planner => planner.EventType == command.Type) is not { } planner)
        {
            LogNoPlanner(command.Type, command.EventId);
            return DeliveryOutcome.GiveUp;
        }

        var outcome = DeliveryOutcome.Done;
        foreach (var notification in await planner.PlanAsync(command.Ids, cancellationToken))
        {
            var next = notification.Channel == NotificationChannel.Email
                ? await DeliverAsync(command, notification, cancellationToken)
                : await DeliverToPhoneAsync(command, notification, cancellationToken);
            outcome = next > outcome ? next : outcome;
        }

        return outcome;
    }

    /// <summary>
    /// The planner chooses the channel for the first try. After that the message stays with it, and only goes from
    /// WhatsApp to its fallback, never back.
    /// </summary>
    private async Task<DeliveryOutcome> DeliverToPhoneAsync(
        DeliverEventCommand command, PlannedNotification notification, CancellationToken cancellationToken)
    {
        var channel = await log.FindPhoneChannelAsync(command.EventId, notification.Recipient, cancellationToken) ?? notification.Channel;
        var fallback = notification.Fallback ?? notification.Through(NotificationChannel.Sms);
        if (channel != NotificationChannel.Whatsapp)
        {
            return await DeliverAsync(command, fallback, cancellationToken);
        }

        var outcome = await DeliverAsync(command, notification.Through(channel), cancellationToken);
        return outcome is DeliveryOutcome.GiveUp ? await DeliverAsync(command, fallback, cancellationToken) : outcome;
    }

    private async Task<DeliveryOutcome> DeliverAsync(
        DeliverEventCommand command, PlannedNotification notification, CancellationToken cancellationToken)
    {
        if (notification.Message is not { } message)
        {
            await log.SkipAsync(command.EventId, notification, cancellationToken);
            return DeliveryOutcome.Done;
        }

        var claim = await log.ClaimAsync(command.EventId, notification, command.Retry, cancellationToken);
        if (claim.Outcome != ClaimOutcome.Claimed)
        {
            return claim.Outcome switch
            {
                ClaimOutcome.Finished => DeliveryOutcome.Done,
                ClaimOutcome.RetryLater => DeliveryOutcome.Retry,
                ClaimOutcome.Busy => DeliveryOutcome.LookAgain,
                _ => DeliveryOutcome.GiveUp,
            };
        }

        var result = await SendAsync(command.EventId, notification.Channel, message, cancellationToken);
        var isWhatsapp = notification.Channel == NotificationChannel.Whatsapp;
        var isLastTry = command.Retry >= NotificationRules.RetryDelays.Count || claim.Try >= NotificationRules.MaxTriesOf(notification.Channel);
        var (status, outcome) = result.Status switch
        {
            SendStatus.Sent => (NotificationStatus.Sent, DeliveryOutcome.Done),
            SendStatus.Delivered => (NotificationStatus.Delivered, DeliveryOutcome.Done),

            // A number without WhatsApp can still get an SMS.
            SendStatus.Rejected when isWhatsapp => (NotificationStatus.Failed, DeliveryOutcome.GiveUp),
            SendStatus.Rejected => (NotificationStatus.Failed, DeliveryOutcome.Done),
            _ when isLastTry => (NotificationStatus.Failed, DeliveryOutcome.GiveUp),
            _ => (NotificationStatus.Retrying, DeliveryOutcome.Retry),
        };
        await log.FinishAsync(command.EventId, notification, claim, status, result, cancellationToken);
        LogTried(notification.Channel, command.EventId, status, claim.Try, result.Error);
        return outcome;
    }

    private async Task<SendResult> SendAsync(
        string eventId, NotificationChannel channel, OutgoingMessage message, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(NotificationRules.SendTimeout);
        try
        {
            return await senders.Single(sender => sender.Channel == channel).SendAsync(message, timeout.Token);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            // One provider that is down must not stop the messages to the others.
            LogSenderFailed(e, channel, eventId);
            return SendResult.Failed(timeout.IsCancellationRequested ? "TIMEOUT" : "SENDER_ERROR");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Message by {Channel} for event {EventId} is {Status} after try {Try}, error {Error}")]
    private partial void LogTried(NotificationChannel channel, string eventId, NotificationStatus status, int @try, string? error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The sender for {Channel} failed for event {EventId}")]
    private partial void LogSenderFailed(Exception exception, NotificationChannel channel, string eventId);

    [LoggerMessage(Level = LogLevel.Error, Message = "No planner knows the event type {EventType} of event {EventId}")]
    private partial void LogNoPlanner(string eventType, string eventId);
}
