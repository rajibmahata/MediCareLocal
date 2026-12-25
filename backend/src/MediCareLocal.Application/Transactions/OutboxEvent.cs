namespace MediCareLocal.Application.Transactions;

/// <summary>Something that the worker must tell people about. The events are listed in <c>docs/NOTIFICATIONS.md</c>.</summary>
public sealed class OutboxEvent
{
    /// <param name="type">The event, such as <c>BOOKING_CONFIRMED</c>.</param>
    /// <param name="ids">Ids only, such as <c>bookingId</c>. The worker loads the rest when it sends.</param>
    public OutboxEvent(string type, params (string Name, string Id)[] ids)
    {
        Type = SafeText.Constant(type);
        Ids = ids.ToDictionary(id => SafeText.Field(id.Name), id => SafeText.ObjectId(id.Id));
    }

    public string Type { get; }

    public IReadOnlyDictionary<string, string> Ids { get; }

    /// <summary>In UTC. The worker leaves the event alone until then. Empty means at once.</summary>
    public DateTime? NotBefore { get; init; }
}
