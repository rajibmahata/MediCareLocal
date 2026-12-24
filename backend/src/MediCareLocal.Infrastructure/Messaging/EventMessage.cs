using System.Text.Json;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>The body of a queue message. Ids only, no personal data.</summary>
internal sealed record EventMessage(string EventId, string Type, IReadOnlyDictionary<string, string> Ids)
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
