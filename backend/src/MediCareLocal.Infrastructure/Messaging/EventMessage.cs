using System.Text.Json;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>The body of a queue message. Ids only, no personal data.</summary>
/// <param name="EventId">The id of the event itself.</param>
/// <param name="Type">Such as <c>BOOKING_CONFIRMED</c>.</param>
/// <param name="Ids">Such as <c>bookingId</c>.</param>
/// <param name="Attempt">The attempts of the outbox record when it was published. It shows whether a copy is out of date.</param>
internal sealed record EventMessage(string EventId, string Type, IReadOnlyDictionary<string, string> Ids, int Attempt = 0)
{
    public byte[] ToBytes() => JsonSerializer.SerializeToUtf8Bytes(this, JsonSerializerOptions.Web);

    /// <summary>The message, or nothing when it is not one of ours.</summary>
    public static EventMessage? Read(ReadOnlySpan<byte> body)
    {
        try
        {
            return JsonSerializer.Deserialize<EventMessage>(body, JsonSerializerOptions.Web) is { EventId: not null, Type: not null, Ids: not null } message
                ? message
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
