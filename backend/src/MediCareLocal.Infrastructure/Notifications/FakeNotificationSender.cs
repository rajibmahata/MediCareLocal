using MediCareLocal.Application.Notifications;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Notifications;

/// <summary>
/// Writes the message to the collection <c>fakeMessages</c> and sends nothing, so that no test or
/// developer can message a real person by mistake. The records are deleted after a day.
/// </summary>
internal sealed class FakeNotificationSender(NotificationChannel channel, IMongoDatabase database, TimeProvider time)
    : INotificationSender
{
    public NotificationChannel Channel => channel;

    public async Task<SendResult> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var document = new FakeMessageDocument
        {
            Id = ObjectId.GenerateNewId(),
            Channel = channel,
            To = message.To,
            Template = message.Template,
            Locale = message.Locale,
            Subject = message.Subject,
            Text = message.Text,
            CreatedAt = now,
            UpdatedAt = now,
        };
        await database.GetCollection<FakeMessageDocument>(FakeMessageDocument.Collection)
            .InsertOneAsync(document, cancellationToken: cancellationToken);
        return SendResult.Sent(document.Id.ToString());
    }
}
