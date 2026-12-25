using System.Text.Json.Nodes;

namespace MediCareLocal.Application.Notifications;

/// <summary>Reads what the messaging provider posts to us. Each provider signs and writes it in its own way.</summary>
public interface IMessagingWebhook
{
    /// <summary>The header that holds the signature.</summary>
    string SignatureHeader { get; }

    /// <summary>Whether this can be a signature at all. It is asked first, so that a stranger cannot make us read a body.</summary>
    bool LooksSigned(string signature);

    /// <summary>Whether the provider signed exactly these bytes. False when no secret is set.</summary>
    bool IsSigned(string signature, ReadOnlySpan<byte> body);

    /// <summary>The reports in a signed body. Anything else in it is left out.</summary>
    IReadOnlyList<DeliveryReport> Read(JsonObject body);
}
