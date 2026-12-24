using MediCareLocal.Application.Notifications;
using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Notifications;

internal sealed class FakeMessageDocument
{
    public const string Collection = "fakeMessages";

    public ObjectId Id { get; init; }

    public required NotificationChannel Channel { get; init; }

    public required string To { get; init; }

    public required string Template { get; init; }

    public required string Locale { get; init; }

    public string? Subject { get; init; }

    public required string Text { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
