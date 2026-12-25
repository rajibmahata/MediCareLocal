using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediCareLocal.Application.Notifications;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Notifications;

/// <summary>
/// Our own format, until a provider is chosen (D-11):
/// <c>{"reports":[{"messageId":"...","status":"DELIVERED"}]}</c>, with the HMAC-SHA256 of the body in a header.
/// </summary>
internal sealed class SignedWebhook(IOptions<MessagingOptions> options) : IMessagingWebhook
{
    private const string Prefix = "sha256=";

    public string SignatureHeader => "X-Signature-256";

    public bool LooksSigned(string signature) =>
        options.Value.WebhookSecret.Length > 0
        && signature.Length == Prefix.Length + (2 * HMACSHA256.HashSizeInBytes)
        && signature.StartsWith(Prefix, StringComparison.Ordinal);

    public bool IsSigned(string signature, ReadOnlySpan<byte> body)
    {
        if (!LooksSigned(signature))
        {
            return false;
        }

        var expected = Prefix + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.Value.WebhookSecret), body));
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }

    public IReadOnlyList<DeliveryReport> Read(JsonObject body) =>
        body["reports"] is JsonArray reports ? [.. reports.OfType<JsonObject>().Select(ReadOne).OfType<DeliveryReport>()] : [];

    // Other statuses, such as SENT, tell us nothing new.
    private static DeliveryReport? ReadOne(JsonObject report) => (Text(report["messageId"]), Text(report["status"])) switch
    {
        ({ } id, "DELIVERED" or "READ") => new DeliveryReport(id, Arrived: true),
        ({ } id, "FAILED") => new DeliveryReport(id, Arrived: false),
        _ => null,
    };

    private static string? Text(JsonNode? node) => node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;
}
