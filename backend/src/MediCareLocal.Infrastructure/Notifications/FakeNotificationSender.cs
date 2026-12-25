using MediCareLocal.Application.Notifications;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Notifications;

/// <summary>
/// Writes the message to the collection <c>fakeMessages</c> and sends nothing, so that no test or
/// developer can message a real person by mistake. The records are deleted after a day.
/// </summary>
internal sealed class FakeNotificationSender(NotificationChannel channel, IMongoDatabase database, TimeProvider time, IHostEnvironment? environment = null)
    : INotificationSender
{
    public NotificationChannel Channel => channel;

    public async Task<SendResult> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        // A copy of the database would then be enough to get in.
        if (message.HoldsSecret && environment?.IsProduction() == true)
        {
            return SendResult.Rejected("NO_REAL_SENDER");
        }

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

        // Nobody will report that it arrived, and an SMS would follow after two minutes.
        return channel == NotificationChannel.Whatsapp
            ? SendResult.Delivered(document.Id.ToString())
            : SendResult.Sent(document.Id.ToString());
    }
}
