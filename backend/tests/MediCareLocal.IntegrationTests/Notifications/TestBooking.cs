using System.Collections.Concurrent;
using MediCareLocal.Application.Notifications;

namespace MediCareLocal.IntegrationTests.Notifications;

/// <summary>Stands in for the booking planner, so that these tests need no booking. One patient gets an SMS and an email.</summary>
internal sealed class TestBookingPlanner : INotificationPlanner
{
    public const string PatientId = "65f0c0ffee65f0c0ffee65f0";

    public string EventType => "BOOKING_CONFIRMED";

    /// <summary>What the consent of the patient allows at this moment.</summary>
    public NotificationChannel PhoneChannel { get; set; } = NotificationChannel.Sms;

    /// <summary>Set to skip the patient, as when the booking has changed.</summary>
    public string? SkipReason { get; set; }

    public Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PlannedNotification>>(
        [
            Plan(PhoneChannel, "+910000000000", ids["bookingId"]),
            Plan(NotificationChannel.Email, "patient@example.com", ids["bookingId"]),
        ]);

    private PlannedNotification Plan(NotificationChannel channel, string to, string bookingId)
    {
        var patient = new Recipient(RecipientType.Patient, PatientId);
        return SkipReason is not null
            ? PlannedNotification.Skip(patient, channel, SkipReason)
            : PlannedNotification.Send(
                patient,
                channel,
                new OutgoingMessage { To = to, Template = "booking_confirmed", Locale = "en", Text = bookingId },
                templateVersion: 1);
    }
}

/// <summary>A provider that answers what the test wants, and remembers every message it was given.</summary>
internal sealed class ScriptedSender(NotificationChannel channel) : INotificationSender
{
    private readonly ConcurrentQueue<OutgoingMessage> _messages = [];

    public NotificationChannel Channel => channel;

    public Func<Task<SendResult>> Answer { get; set; } = () => Task.FromResult(SendResult.Sent("provider-1"));

    public IReadOnlyCollection<OutgoingMessage> Messages => _messages;

    public Task<SendResult> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);
        return Answer();
    }
}
