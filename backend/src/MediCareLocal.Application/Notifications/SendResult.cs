using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Notifications;

public enum SendStatus
{
    /// <summary>The provider accepted the message.</summary>
    Sent,

    /// <summary>It has arrived. Most providers say this later, in a <see cref="DeliveryReport"/>.</summary>
    Delivered,

    /// <summary>It did not work now, and can work later.</summary>
    Failed,

    /// <summary>It can never work, such as an invalid number. It is not tried again.</summary>
    Rejected,
}

public sealed class SendResult
{
    private SendResult(SendStatus status, string? providerMessageId, string? error)
    {
        Status = status;
        ProviderMessageId = providerMessageId;
        Error = error;
    }

    public SendStatus Status { get; }

    public string? ProviderMessageId { get; }

    /// <summary>A short code. It is stored and shown to admins, so it has no personal data.</summary>
    public string? Error { get; }

    public static SendResult Sent(string? providerMessageId) => new(SendStatus.Sent, providerMessageId, null);

    public static SendResult Delivered(string? providerMessageId) => new(SendStatus.Delivered, providerMessageId, null);

    /// <param name="error">A code such as <c>PROVIDER_UNAVAILABLE</c>, never the text of the provider.</param>
    public static SendResult Failed(string error) => new(SendStatus.Failed, null, SafeText.Constant(error));

    /// <param name="error">A code such as <c>INVALID_NUMBER</c>, never the text of the provider.</param>
    public static SendResult Rejected(string error) => new(SendStatus.Rejected, null, SafeText.Constant(error));
}
