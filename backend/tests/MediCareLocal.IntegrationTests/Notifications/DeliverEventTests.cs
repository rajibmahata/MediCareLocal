using MediCareLocal.Application.Notifications;
using MediCareLocal.Infrastructure.Mongo.Migrations;
using MediCareLocal.Infrastructure.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;

namespace MediCareLocal.IntegrationTests.Notifications;

/// <summary>The rules of one event, with a real database, a provider that can fail, and a clock that can jump.</summary>
public sealed class DeliverEventTests : IAsyncLifetime
{
    private readonly TestDatabase _database;
    private readonly MovableTime _time = new();
    private readonly TestBookingPlanner _planner = new();
    private readonly ScriptedSender _sms = new(NotificationChannel.Sms);
    private readonly ScriptedSender _email = new(NotificationChannel.Email);

    public DeliverEventTests(SharedDependencies shared) => _database = new TestDatabase(shared);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await new NotificationIndexes().RunAsync(_database.Mongo, Cancel);

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Deliver_WhenSent_StoresARecordWithoutPersonalData()
    {
        Assert.Equal(DeliveryOutcome.Done, await Deliver());

        var record = await Record("SMS");
        Assert.Equal("SENT", record["status"].AsString);
        Assert.Equal("provider-1", record["providerMessageId"].AsString);
        Assert.Equal("PATIENT", record["recipientType"].AsString);
        Assert.Equal(ObjectId.Parse(TestBookingPlanner.PatientId), record["recipientId"].AsObjectId);
        Assert.Equal("booking_confirmed", record["templateId"].AsString);
        Assert.Single(record["attempts"].AsBsonArray);
        Assert.DoesNotContain("+91", record.ToJson(), StringComparison.Ordinal);
        Assert.Equal("SENT", (await Record("EMAIL"))["status"].AsString);
    }

    [Fact]
    public async Task Deliver_WhenTwentyWorkersAtOnce_SendsOneMessage()
    {
        // A slow provider, so that the others arrive while the first one is sending.
        _sms.Answer = async () =>
        {
            await Task.Delay(100, Cancel);
            return SendResult.Sent(null);
        };

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => Deliver(), Cancel)));

        Assert.Single(_sms.Messages);
        Assert.Single(_email.Messages);
    }

    [Fact]
    public async Task Deliver_WhenOneChannelFails_TriesOnlyThatOneAgain()
    {
        _sms.Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
        Assert.Equal(DeliveryOutcome.Retry, await Deliver());
        Assert.Equal("RETRYING", (await Record("SMS"))["status"].AsString);

        _sms.Answer = () => Task.FromResult(SendResult.Sent("provider-2"));
        Assert.Equal(DeliveryOutcome.Done, await Deliver(retry: 1));

        Assert.Equal(2, _sms.Messages.Count);
        Assert.Single(_email.Messages);
        var record = await Record("SMS");
        Assert.Equal("SENT", record["status"].AsString);
        Assert.Equal("PROVIDER_UNAVAILABLE", record["attempts"][0]["error"].AsString);
        Assert.Equal(BsonNull.Value, record["attempts"][1]["error"]);
    }

    [Fact]
    public async Task Deliver_WhenACopyArrivesBeforeTheNextTry_DoesNotSendEarly()
    {
        _sms.Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
        await Deliver();

        Assert.Equal(DeliveryOutcome.Retry, await Deliver());

        Assert.Single(_sms.Messages);
    }

    [Fact]
    public async Task Deliver_WhenEveryTryFails_GivesUpAfterSix()
    {
        _sms.Answer = () => throw new HttpRequestException("The provider is down.");
        for (var retry = 0; retry < 5; retry++)
        {
            Assert.Equal(DeliveryOutcome.Retry, await Deliver(retry));
        }

        Assert.Equal(DeliveryOutcome.GiveUp, await Deliver(retry: 5));

        Assert.Equal(6, _sms.Messages.Count);
        var record = await Record("SMS");
        Assert.Equal("FAILED", record["status"].AsString);
        Assert.Equal(6, record["attempts"].AsBsonArray.Count);
        Assert.Equal("SENDER_ERROR", record["attempts"][5]["error"].AsString);
    }

    [Fact]
    public async Task Deliver_WhenTheNumberIsInvalid_IsNotTriedAgain()
    {
        _sms.Answer = () => Task.FromResult(SendResult.Rejected("INVALID_NUMBER"));

        Assert.Equal(DeliveryOutcome.Done, await Deliver());
        Assert.Equal(DeliveryOutcome.Done, await Deliver(retry: 1));

        Assert.Single(_sms.Messages);
        Assert.Equal("FAILED", (await Record("SMS"))["status"].AsString);
    }

    [Fact]
    public async Task Deliver_WhenAWorkerCrashedWhileSending_SendsAfterTwoMinutes()
    {
        await CrashWhileSending();

        Assert.Equal(DeliveryOutcome.LookAgain, await Deliver());
        Assert.Empty(_sms.Messages);

        _time.Pass(TimeSpan.FromSeconds(121));
        Assert.Equal(DeliveryOutcome.Done, await Deliver());
        Assert.Single(_sms.Messages);
        Assert.Equal("SENT", (await Record("SMS"))["status"].AsString);
    }

    [Fact]
    public async Task Deliver_WhenEveryWorkerCrashes_GivesUpAfterSix()
    {
        for (var crash = 0; crash < 6; crash++)
        {
            await CrashWhileSending();
            _time.Pass(TimeSpan.FromSeconds(121));
        }

        Assert.Equal(DeliveryOutcome.GiveUp, await Deliver());

        Assert.Empty(_sms.Messages);
        Assert.Equal("FAILED", (await Record("SMS"))["status"].AsString);
    }

    [Fact]
    public async Task Finish_WhenAnotherWorkerTookOver_ChangesNothing()
    {
        var notification = await SmsPlan();
        var log = new MongoNotificationLog(_database.Mongo, _time);
        var slow = await log.ClaimAsync("event-1", notification, retry: 0, Cancel);
        _time.Pass(TimeSpan.FromSeconds(121));
        await log.ClaimAsync("event-1", notification, retry: 0, Cancel);

        await log.FinishAsync("event-1", notification, slow, NotificationStatus.Retrying, SendResult.Failed("TIMEOUT"), Cancel);

        Assert.Equal("SENDING", (await Record("SMS"))["status"].AsString);
    }

    [Fact]
    public async Task Deliver_WhenThePlannerSkips_RecordsWhyAndSendsNothing()
    {
        _planner.SkipReason = "PERSON_ERASED";

        Assert.Equal(DeliveryOutcome.Done, await Deliver());

        Assert.Empty(_sms.Messages);
        var record = await Record("SMS");
        Assert.Equal("SKIPPED", record["status"].AsString);
        Assert.Equal("PERSON_ERASED", record["skipReason"].AsString);
    }

    [Fact]
    public async Task Deliver_WhenThePersonIsErasedBetweenTries_StopsTrying()
    {
        _sms.Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
        await Deliver();
        _planner.SkipReason = "PERSON_ERASED";

        Assert.Equal(DeliveryOutcome.Done, await Deliver(retry: 1));

        Assert.Single(_sms.Messages);
        Assert.Equal("SKIPPED", (await Record("SMS"))["status"].AsString);
        Assert.Equal("SENT", (await Record("EMAIL"))["status"].AsString);
    }

    [Fact]
    public async Task Deliver_WhenNoPlannerKnowsTheEvent_GivesUp() =>
        Assert.Equal(DeliveryOutcome.GiveUp, await Deliver(type: "UNKNOWN_EVENT"));

    private Task<DeliveryOutcome> Deliver(int retry = 0, string type = "BOOKING_CONFIRMED") =>
        new DeliverEvent(
            [_planner], [_sms, _email], new MongoNotificationLog(_database.Mongo, _time), NullLogger<DeliverEvent>.Instance)
            .RunAsync(new DeliverEventCommand("event-1", type, new Dictionary<string, string> { ["bookingId"] = "b1" }, retry), Cancel);

    // A worker that stops here has claimed the message and saved no result.
    private async Task CrashWhileSending()
    {
        var claim = await new MongoNotificationLog(_database.Mongo, _time).ClaimAsync("event-1", await SmsPlan(), retry: 0, Cancel);
        Assert.Equal(ClaimOutcome.Claimed, claim.Outcome);
    }

    private async Task<PlannedNotification> SmsPlan() =>
        (await _planner.PlanAsync(new Dictionary<string, string> { ["bookingId"] = "b1" }, Cancel))[0];

    private async Task<BsonDocument> Record(string channel) =>
        Assert.Single(await _database.All("notifications"), record => record["channel"] == channel);
}
