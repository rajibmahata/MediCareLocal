using MediCareLocal.Application.Notifications;
using MediCareLocal.Infrastructure.Mongo;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Notifications;

internal sealed class MongoNotificationLog(IMongoDatabase database, TimeProvider time) : INotificationLog
{
    private static readonly FilterDefinitionBuilder<NotificationDocument> Filter = Builders<NotificationDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<NotificationDocument> Update = Builders<NotificationDocument>.Update;

    private readonly IMongoCollection<NotificationDocument> _records =
        database.GetCollection<NotificationDocument>(NotificationDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<NotificationChannel?> FindPhoneChannelAsync(string eventId, Recipient recipient, CancellationToken cancellationToken)
    {
        var tried = await _records
            .Find(Filter.Eq(record => record.EventId, eventId)
                & Filter.Eq(record => record.RecipientId, BsonId.From(recipient.Id))
                & Filter.In(record => record.Channel, [NotificationChannel.Whatsapp, NotificationChannel.Sms]))
            .Project(record => new { record.Channel, record.Status })
            .ToListAsync(cancellationToken);
        if (tried.Count == 0)
        {
            return null;
        }

        return tried.Exists(record => record.Channel == NotificationChannel.Sms || record.Status == NotificationStatus.Failed)
            ? NotificationChannel.Sms
            : NotificationChannel.Whatsapp;
    }

    public async Task<NotificationClaim> ClaimAsync(
        string eventId, PlannedNotification notification, int retry, CancellationToken cancellationToken)
    {
        // The unique index lets only one worker insert the record.
        if (await TryInsertAsync(eventId, notification, NotificationStatus.Sending, cancellationToken))
        {
            return new NotificationClaim(ClaimOutcome.Claimed, 1);
        }

        var now = Now;
        var key = Key(eventId, notification);
        var isLost = Filter.Eq(record => record.Status, NotificationStatus.Sending)
            & Filter.Lt(record => record.UpdatedAt, now - NotificationRules.LostAfter);
        var isDue = Filter.Eq(record => record.Status, NotificationStatus.Retrying) & HasAtMostTries(retry);
        var message = notification.Message!;
        var claimed = await _records.FindOneAndUpdateAsync(
            key & (isDue | (isLost & HasAtMostTries(NotificationRules.MaxTriesOf(notification.Channel) - 1))),
            Update.Set(record => record.Status, NotificationStatus.Sending)
                .Push(record => record.Attempts, new NotificationAttempt { At = now })
                .Set(record => record.TemplateId, message.Template)
                .Set(record => record.TemplateVersion, notification.TemplateVersion)
                .Set(record => record.Locale, message.Locale)
                .Set(record => record.UpdatedAt, now),
            new FindOneAndUpdateOptions<NotificationDocument> { ReturnDocument = ReturnDocument.After },
            cancellationToken);
        if (claimed is not null)
        {
            return new NotificationClaim(ClaimOutcome.Claimed, claimed.Attempts.Count);
        }

        var gaveUp = await _records.UpdateOneAsync(
            key & isLost,
            Update.Set(record => record.Status, NotificationStatus.Failed).Set(record => record.UpdatedAt, now),
            cancellationToken: cancellationToken);
        if (gaveUp.MatchedCount > 0)
        {
            return new NotificationClaim(ClaimOutcome.GaveUp);
        }

        var status = await _records.Find(key).Project(record => record.Status).SingleAsync(cancellationToken);
        return new NotificationClaim(status switch
        {
            NotificationStatus.Sending => ClaimOutcome.Busy,
            NotificationStatus.Retrying => ClaimOutcome.RetryLater,
            _ => ClaimOutcome.Finished,
        });
    }

    public Task FinishAsync(
        string eventId,
        PlannedNotification notification,
        NotificationClaim claim,
        NotificationStatus status,
        SendResult result,
        CancellationToken cancellationToken)
    {
        var now = Now;
        DateTime? fallbackAt = notification.Channel == NotificationChannel.Whatsapp && status == NotificationStatus.Sent
            ? now + NotificationRules.DeliverWhatsappWithin
            : null;
        return _records.UpdateOneAsync(
            Key(eventId, notification)
                & Filter.Eq(record => record.Status, NotificationStatus.Sending)
                & Filter.Size(record => record.Attempts, claim.Try),
            Update.Set(record => record.Status, status)
                .Set(record => record.ProviderMessageId, result.ProviderMessageId)
                .Set(record => record.Attempts.ElementAt(claim.Try - 1).Error, result.Error)
                .Set(record => record.FallbackAt, fallbackAt)
                .Set(record => record.UpdatedAt, now),
            cancellationToken: cancellationToken);
    }

    public async Task SkipAsync(string eventId, PlannedNotification notification, CancellationToken cancellationToken)
    {
        if (await TryInsertAsync(eventId, notification, NotificationStatus.Skipped, cancellationToken))
        {
            return;
        }

        await _records.UpdateOneAsync(
            Key(eventId, notification) & Filter.Eq(record => record.Status, NotificationStatus.Retrying),
            Update.Set(record => record.Status, NotificationStatus.Skipped)
                .Set(record => record.SkipReason, notification.SkipReason)
                .Set(record => record.UpdatedAt, Now),
            cancellationToken: cancellationToken);
    }

    private async Task<bool> TryInsertAsync(
        string eventId, PlannedNotification notification, NotificationStatus status, CancellationToken cancellationToken)
    {
        var now = Now;
        var document = new NotificationDocument
        {
            EventId = eventId,
            RecipientType = notification.Recipient.Type,
            RecipientId = BsonId.From(notification.Recipient.Id),
            Channel = notification.Channel,
            TemplateId = notification.Message?.Template,
            TemplateVersion = notification.Message is null ? null : notification.TemplateVersion,
            Locale = notification.Message?.Locale,
            Status = status,
            SkipReason = notification.SkipReason,
            Attempts = status == NotificationStatus.Sending ? [new NotificationAttempt { At = now }] : [],
            CreatedAt = now,
            UpdatedAt = now,
        };
        try
        {
            await _records.InsertOneAsync(document, cancellationToken: cancellationToken);
            return true;
        }
        catch (MongoWriteException e) when (e.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    private static FilterDefinition<NotificationDocument> Key(string eventId, PlannedNotification notification) =>
        Filter.Eq(record => record.EventId, eventId)
        & Filter.Eq(record => record.RecipientId, BsonId.From(notification.Recipient.Id))
        & Filter.Eq(record => record.Channel, notification.Channel);

    private static FilterDefinition<NotificationDocument> HasAtMostTries(int tries) =>
        Filter.SizeLte(record => record.Attempts, tries);
}
