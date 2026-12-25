namespace MediCareLocal.Application.Notifications;

/// <summary>What the provider says about a message that it accepted before.</summary>
/// <param name="MessageId">The id that the provider gave the message.</param>
/// <param name="Arrived">False when it can no longer arrive.</param>
public sealed record DeliveryReport(string MessageId, bool Arrived);

/// <summary>
/// Follows messages after the provider accepted them. When a WhatsApp message does not arrive, its event goes back
/// to the outbox. The planner then runs again, so an SMS is sent only when the message is still true.
/// </summary>
public interface IDeliveryReports
{
    /// <summary>Saves a report. One about a message that we do not know, such as a login code, changes nothing.</summary>
    Task SaveAsync(DeliveryReport report, CancellationToken cancellationToken);

    /// <summary>Gives up on every WhatsApp message that has not arrived in time, and returns how many there were.</summary>
    Task<int> FallBackAsync(CancellationToken cancellationToken);
}
