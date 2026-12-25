using MediCareLocal.Application.Notifications;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>Set in code. Only tests use other values.</summary>
internal sealed class NotificationQueueOptions
{
    public string Queue { get; set; } = "notifications";

    public IReadOnlyList<TimeSpan> RetryDelays { get; set; } = NotificationRules.RetryDelays;

    /// <summary>The wait while another worker is sending. After it, a crashed worker is recognised.</summary>
    public TimeSpan LookAgainDelay { get; set; } = NotificationRules.LostAfter;

    /// <summary>How often an empty outbox is read.</summary>
    public TimeSpan PollEvery { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>How often the worker looks for WhatsApp messages that did not arrive.</summary>
    public TimeSpan LookForUndeliveredEvery { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>The wait after the queue did not take an event, and before a lost consumer starts again.</summary>
    public TimeSpan RecoverAfter { get; set; } = TimeSpan.FromSeconds(10);
}
