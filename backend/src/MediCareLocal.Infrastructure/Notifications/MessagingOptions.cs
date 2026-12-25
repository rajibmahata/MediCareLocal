using MediCareLocal.Infrastructure.Auth;

namespace MediCareLocal.Infrastructure.Notifications;

public sealed class MessagingOptions
{
    public const string Section = "Messaging";

    /// <summary>Writes messages to the database and sends nothing.</summary>
    public const string Fake = "fake";

    /// <summary>
    /// Outside production, no value means <see cref="Fake"/>. Production must name its provider, so
    /// that a missing setting does not silently send nothing.
    /// </summary>
    public string Provider { get; set; } = "";

    /// <summary>
    /// Proves that a delivery report comes from the provider. While it is empty, every report is refused, and an SMS
    /// follows each WhatsApp message. Only the API has it.
    /// </summary>
    public string WebhookSecret { get; set; } = "";

    // The real provider (D-11) is not chosen. It must be refused outside production when it is added.
    // It must also require the secret, bring its own IMessagingWebhook, and say when a message arrived.
    internal bool HasKnownProvider() => Provider == Fake;

    internal bool HasGoodWebhookSecret(bool isProduction) => WebhookSecret.Length == 0 || KeyRules.IsGood(WebhookSecret, isProduction);
}
