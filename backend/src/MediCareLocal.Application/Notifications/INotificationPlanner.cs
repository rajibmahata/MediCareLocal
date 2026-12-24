namespace MediCareLocal.Application.Notifications;

/// <summary>
/// Turns one type of event into messages. Each event of <c>docs/NOTIFICATIONS.md</c> has one planner.
/// It runs just before sending, and again before every new try, so it always loads the current
/// name, phone, language and consent. When a person was erased or the booking has changed, it
/// returns <see cref="PlannedNotification.Skip"/> and does not leave the recipient out.
/// </summary>
public interface INotificationPlanner
{
    /// <summary>The event, such as <c>BOOKING_CONFIRMED</c>.</summary>
    string EventType { get; }

    /// <param name="ids">The ids of the event, such as <c>bookingId</c>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken);
}
