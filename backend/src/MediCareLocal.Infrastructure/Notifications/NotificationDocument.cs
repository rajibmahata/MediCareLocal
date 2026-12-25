using MediCareLocal.Application.Notifications;
using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Notifications;

internal sealed class NotificationDocument
{
    public const string Collection = "notifications";

    public ObjectId Id { get; init; }

    public required string EventId { get; init; }

    public required RecipientType RecipientType { get; init; }

    public required BsonValue RecipientId { get; init; }

    public required NotificationChannel Channel { get; init; }

    /// <summary>Key of the template. Empty when the message was skipped, like the version and the locale.</summary>
    public string? TemplateId { get; init; }

    public int? TemplateVersion { get; init; }

    public string? Locale { get; init; }

    public required NotificationStatus Status { get; init; }

    public string? SkipReason { get; init; }

    public string? ProviderMessageId { get; init; }

    /// <summary>When an SMS follows, while a WhatsApp message is SENT and has not arrived.</summary>
    public DateTime? FallbackAt { get; init; }

    public required IReadOnlyList<NotificationAttempt> Attempts { get; init; }

    public required DateTime CreatedAt { get; init; }

    /// <summary>While the status is SENDING, this is when the try began.</summary>
    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}

/// <summary>One try. It is saved before sending, so a try that crashed counts too.</summary>
internal sealed class NotificationAttempt
{
    public required DateTime At { get; init; }

    /// <summary>A code such as <c>PROVIDER_UNAVAILABLE</c>, never the text of the provider.</summary>
    public string? Error { get; init; }
}
