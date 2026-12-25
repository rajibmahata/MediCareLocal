using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure.Messaging;
using MediCareLocal.Infrastructure.Mongo.Migrations;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MediCareLocal.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Notifications;

/// <summary>From WhatsApp to SMS (QA-NOTIF-02), with a real database, providers that can fail, and a clock that can jump.</summary>
public sealed class FallbackTests : IAsyncLifetime
{
    private const string MessageId = "whatsapp-1";

    private readonly TestDatabase _database;
    private readonly MovableTime _time = new();
    private readonly TestBookingPlanner _planner = new() { PhoneChannel = NotificationChannel.Whatsapp };
    private readonly ScriptedSender _whatsapp = new(NotificationChannel.Whatsapp) { Answer = () => Task.FromResult(SendResult.Sent(MessageId)) };
    private readonly ScriptedSender _sms = new(NotificationChannel.Sms) { Answer = () => Task.FromResult(SendResult.Sent("sms-1")) };
    private readonly ScriptedSender _email = new(NotificationChannel.Email) { Answer = () => Task.FromResult(SendResult.Sent("email-1")) };

    public FallbackTests(SharedDependencies shared) => _database = new TestDatabase(shared);

    public static TheoryData<string> Failures => ["PROVIDER_UNAVAILABLE", "INVALID_NUMBER", "SENDER_ERROR"];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private OutboxStore Store => new(_database.Mongo, _time);

    public async ValueTask InitializeAsync()
    {
        await new NotificationIndexes().RunAsync(_database.Mongo, Cancel);
        await new DeliveryIndexes().RunAsync(_database.Mongo, Cancel);
        var now = _time.GetUtcNow().UtcDateTime;
        await _database.Collection("outbox").InsertOneAsync(
            new BsonDocument
            {
                ["eventId"] = "event-1",
                ["type"] = "BOOKING_CONFIRMED",
                ["payload"] = new BsonDocument("bookingId", "b1"),
                ["status"] = "SENT",
                ["attempts"] = 1,
                ["nextAttemptAt"] = now,
                ["leaseUntil"] = BsonNull.Value,
                ["createdAt"] = now,
                ["updatedAt"] = now,
                ["schemaVersion"] = 1,
            },
            cancellationToken: Cancel);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task WhatsappFails_AnSmsIsSentAtOnceAndBothAttemptsAreStored(string error)
    {
        _whatsapp.Answer = () => error switch
        {
            "SENDER_ERROR" => throw new HttpRequestException("The provider is down."),
            "INVALID_NUMBER" => Task.FromResult(SendResult.Rejected(error)),
            _ => Task.FromResult(SendResult.Failed(error)),
        };

        Assert.Equal(DeliveryOutcome.Done, await Deliver());

        Assert.Equal(Assert.Single(_whatsapp.Messages).Text, Assert.Single(_sms.Messages).Text);
        var whatsapp = await Record("WHATSAPP");
        Assert.Equal("FAILED", whatsapp["status"].AsString);
        Assert.Equal(error, Assert.Single(whatsapp["attempts"].AsBsonArray)["error"].AsString);
        var sms = await Record("SMS");
        Assert.Equal("SENT", sms["status"].AsString);
        Assert.Single(sms["attempts"].AsBsonArray);
        Assert.Single(_email.Messages);
    }

    [Fact]
    public async Task WhatsappWorks_NoSmsIsSent()
    {
        Assert.Equal(DeliveryOutcome.Done, await Deliver());

        Assert.Empty(_sms.Messages);
        Assert.Equal("SENT", (await Record("WHATSAPP"))["status"].AsString);
    }

    [Fact]
    public async Task WhatsappAndSmsFail_OnlyTheSmsIsTriedAgain()
    {
        _whatsapp.Answer = _sms.Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
        Assert.Equal(DeliveryOutcome.Retry, await Deliver());

        _sms.Answer = () => Task.FromResult(SendResult.Sent("sms-1"));
        Assert.Equal(DeliveryOutcome.Done, await Deliver(retry: 1));

        Assert.Single(_whatsapp.Messages);
        Assert.Equal(2, _sms.Messages.Count);
        Assert.Equal("SENT", (await Record("SMS"))["status"].AsString);
    }

    [Fact]
    public async Task TheSmsNumberIsInvalid_NothingIsTriedAgain()
    {
        _whatsapp.Answer = _sms.Answer = () => Task.FromResult(SendResult.Rejected("INVALID_NUMBER"));

        Assert.Equal(DeliveryOutcome.Done, await Deliver());
        Assert.Equal(DeliveryOutcome.Done, await Deliver(retry: 1));

        Assert.Single(_whatsapp.Messages);
        Assert.Single(_sms.Messages);
        Assert.Equal("FAILED", (await Record("SMS"))["status"].AsString);
    }

    [Theory]
    [InlineData(NotificationChannel.Whatsapp, NotificationChannel.Sms)]
    [InlineData(NotificationChannel.Sms, NotificationChannel.Whatsapp)]
    public async Task TheConsentChangesBetweenTries_NobodyGetsTheMessageOnBothChannels(NotificationChannel before, NotificationChannel after)
    {
        _planner.PhoneChannel = before;
        _email.Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
        Assert.Equal(DeliveryOutcome.Retry, await Deliver());

        _planner.PhoneChannel = after;
        await Deliver(retry: 1);

        Assert.Single(_whatsapp.Messages.Concat(_sms.Messages));
        Assert.Equal(2, _email.Messages.Count);
    }

    [Theory]
    [InlineData(NotificationChannel.Whatsapp)]
    [InlineData(NotificationChannel.Sms)]
    public async Task AWorkerCrashedWhileSendingWhatsapp_AnSmsIsSentAfterTwoMinutes(NotificationChannel consentNow)
    {
        var plan = (await _planner.PlanAsync(new Dictionary<string, string> { ["bookingId"] = "b1" }, Cancel))[0];
        await new MongoNotificationLog(_database.Mongo, _time).ClaimAsync("event-1", plan, retry: 0, Cancel);
        _planner.PhoneChannel = consentNow;

        Assert.Equal(DeliveryOutcome.LookAgain, await Deliver());
        Assert.Empty(_sms.Messages);

        _time.Pass(TimeSpan.FromSeconds(121));
        Assert.Equal(DeliveryOutcome.Done, await Deliver());
        Assert.Empty(_whatsapp.Messages);
        Assert.Single(_sms.Messages);
        Assert.Equal("FAILED", (await Record("WHATSAPP"))["status"].AsString);
    }

    [Fact]
    public async Task ThePersonIsErasedAfterWhatsappFailed_TheSmsIsSkipped()
    {
        _whatsapp.Answer = _sms.Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
        await Deliver();
        _planner.SkipReason = "PERSON_ERASED";

        Assert.Equal(DeliveryOutcome.Done, await Deliver(retry: 1));

        Assert.Single(_sms.Messages);
        Assert.Equal("SKIPPED", (await Record("SMS"))["status"].AsString);
        Assert.Equal("FAILED", (await Record("WHATSAPP"))["status"].AsString);
    }

    [Fact]
    public async Task NotDeliveredInTwoMinutes_TheEventGoesBackAndAnSmsIsSent()
    {
        await Deliver();
        _time.Pass(TimeSpan.FromSeconds(119));
        Assert.Equal(0, await FallBack());
        Assert.Equal("SENT", (await Outbox())["status"].AsString);

        _time.Pass(TimeSpan.FromSeconds(1));
        Assert.Equal(1, await FallBack());

        Assert.Equal("PENDING", (await Outbox())["status"].AsString);
        var whatsapp = await Record("WHATSAPP");
        Assert.Equal("FAILED", whatsapp["status"].AsString);
        Assert.Equal("NOT_DELIVERED", whatsapp["attempts"][0]["error"].AsString);

        Assert.Equal(DeliveryOutcome.Done, await Deliver());
        Assert.Single(_whatsapp.Messages);
        Assert.Single(_sms.Messages);
        Assert.Single(_email.Messages);
        Assert.Equal(0, await FallBack());
    }

    [Fact]
    public async Task NotDelivered_WhenTheBookingHasChangedSince_NoSmsIsSent()
    {
        await Deliver();
        _time.Pass(TimeSpan.FromMinutes(2));
        await FallBack();
        _planner.SkipReason = "BOOKING_CHANGED";

        await Deliver();

        Assert.Empty(_sms.Messages);
        Assert.Equal("BOOKING_CHANGED", (await Record("SMS"))["skipReason"].AsString);
    }

    [Fact]
    public async Task NotDelivered_WhenTenWorkersLookAtOnce_TheEventGoesBackOnce()
    {
        await Deliver();
        _time.Pass(TimeSpan.FromMinutes(2));

        var found = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(() => FallBack(), Cancel)));

        Assert.Equal(1, found.Sum());
        Assert.Equal(2, (await Outbox())["attempts"].AsInt32);
    }

    [Fact]
    public async Task DeliveredInTime_NoSmsIsSent()
    {
        await Deliver();
        await Report(MessageId, arrived: true);
        _time.Pass(TimeSpan.FromMinutes(5));

        Assert.Equal(0, await FallBack());
        await Deliver();

        Assert.Empty(_sms.Messages);
        Assert.Equal("DELIVERED", (await Record("WHATSAPP"))["status"].AsString);
    }

    [Fact]
    public async Task TheProviderReportsAFailure_TheEventGoesBackAtOnce()
    {
        await Deliver();

        await Report(MessageId, arrived: false);
        await Report(MessageId, arrived: false);

        Assert.Equal("FAILED", (await Record("WHATSAPP"))["status"].AsString);
        Assert.Equal("PENDING", (await Outbox())["status"].AsString);
        Assert.Equal(2, (await Outbox())["attempts"].AsInt32);
    }

    [Fact]
    public async Task DeliveredLateButBeforeTheSms_NoSmsIsSent()
    {
        await Deliver();
        _time.Pass(TimeSpan.FromMinutes(2));
        await FallBack();
        await Report(MessageId, arrived: true);

        await Deliver();

        Assert.Empty(_sms.Messages);
        Assert.Equal("DELIVERED", (await Record("WHATSAPP"))["status"].AsString);
    }

    [Fact]
    public async Task AFailureAfterTheDelivery_ChangesNothing()
    {
        await Deliver();
        await Report(MessageId, arrived: true);

        await Report(MessageId, arrived: false);

        Assert.Equal("DELIVERED", (await Record("WHATSAPP"))["status"].AsString);
        Assert.Equal("SENT", (await Outbox())["status"].AsString);
    }

    [Fact]
    public async Task AnSmsDidNotArrive_ItIsFailedAndNothingIsSentAgain()
    {
        _planner.PhoneChannel = NotificationChannel.Sms;
        await Deliver();

        await Report("sms-1", arrived: false);

        var sms = await Record("SMS");
        Assert.Equal("FAILED", sms["status"].AsString);
        Assert.Equal("NOT_DELIVERED", sms["attempts"][0]["error"].AsString);
        Assert.Equal("SENT", (await Outbox())["status"].AsString);
        _time.Pass(TimeSpan.FromMinutes(5));
        Assert.Equal(0, await FallBack());
    }

    [Fact]
    public async Task EveryChange_IsAuditedOnce()
    {
        await Deliver();
        _time.Pass(TimeSpan.FromMinutes(2));
        await FallBack();
        await Report(MessageId, arrived: false);
        await Report(MessageId, arrived: true);
        await Report(MessageId, arrived: true);

        var audits = await _database.All("auditLogs");
        Assert.Equal(["MESSAGE_NOT_DELIVERED", "MESSAGE_DELIVERED"], audits.Select(audit => audit["action"].AsString));
        var id = (await Record("WHATSAPP"))["_id"];
        Assert.All(audits, audit => Assert.Equal(id, audit["entityId"]));
    }

    [Fact]
    public async Task TheEventGoesBack_WhoeverHadItBeforeCannotFinishIt()
    {
        await Deliver();
        await _database.Collection("outbox").UpdateOneAsync(
            FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set("status", "PENDING"), cancellationToken: Cancel);
        var before = (await Store.TakeAsync(Cancel))!;
        await Report(MessageId, arrived: false);

        await Store.MarkSentAsync(before, Cancel);
        await Store.MarkFailedAsync("event-1", before.Attempts, Cancel);

        Assert.Equal("PENDING", (await Outbox())["status"].AsString);
        Assert.NotNull(await Store.TakeAsync(Cancel));
    }

    [Fact]
    public async Task TheEventGoesBackWhileTheEmailIsRetrying_NothingIsSentTwice()
    {
        _email.Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
        Assert.Equal(DeliveryOutcome.Retry, await Deliver());
        Assert.Equal(DeliveryOutcome.Retry, await Deliver(retry: 1));
        await Report(MessageId, arrived: false);

        // The new copy starts from the beginning, next to the old one.
        for (var retry = 0; retry < 6; retry++)
        {
            await Deliver(retry);
            await Deliver(Math.Min(retry + 2, 5));
        }

        Assert.Single(_whatsapp.Messages);
        Assert.Single(_sms.Messages);
        Assert.Equal(6, _email.Messages.Count);
        Assert.Equal("FAILED", (await Record("EMAIL"))["status"].AsString);
    }

    private Task<int> FallBack() => WithReports(reports => reports.FallBackAsync(Cancel));

    private Task Report(string messageId, bool arrived) =>
        WithReports(async reports =>
        {
            await reports.SaveAsync(new DeliveryReport(messageId, arrived), Cancel);
            return 0;
        });

    private async Task<int> WithReports(Func<MongoDeliveryReports, Task<int>> work)
    {
        await using var scope = _database.NewScope();
        var services = scope.ServiceProvider;
        return await work(new MongoDeliveryReports(
            _database.Mongo, services.GetRequiredService<MongoSession>(), services.GetRequiredService<IUnitOfWork>(), _time));
    }

    private Task<DeliveryOutcome> Deliver(int retry = 0) =>
        new DeliverEvent(
            [_planner], [_whatsapp, _sms, _email], new MongoNotificationLog(_database.Mongo, _time), NullLogger<DeliverEvent>.Instance)
            .RunAsync(new DeliverEventCommand("event-1", "BOOKING_CONFIRMED", new Dictionary<string, string> { ["bookingId"] = "b1" }, retry), Cancel);

    private async Task<BsonDocument> Outbox() => Assert.Single(await _database.All("outbox"));

    private async Task<BsonDocument> Record(string channel) =>
        Assert.Single(await _database.All("notifications"), record => record["channel"] == channel);
}
