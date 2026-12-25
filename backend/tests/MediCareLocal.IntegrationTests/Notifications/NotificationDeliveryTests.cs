using System.Globalization;
using System.Text;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Notifications;

/// <summary>From the outbox through a real queue to the sender (QA-NOTIF-01).</summary>
public sealed class NotificationDeliveryTests(SharedDependencies shared)
{
    [Fact]
    public async Task TwoWorkers_SendEachMessageOnce()
    {
        var name = TestWorker.NewName();
        await using var first = new TestWorker(shared, name);
        await using var second = new TestWorker(shared, name);
        await first.StartAsync();
        await second.StartAsync();

        var bookings = Enumerable.Range(1, 40).Select(BookingId).ToList();
        foreach (var booking in bookings)
        {
            await first.Confirm(booking);
        }

        await Eventually.IsTrue(async () => await first.OutboxIsAll("SENT") && (await first.All("fakeMessages")).Count >= 80);
        var texts = (await first.All("fakeMessages")).Where(message => message["channel"] == "SMS").Select(message => message["text"].AsString);
        Assert.Equal(bookings.Order(), texts.Order());
        Assert.All(await first.All("notifications"), record => Assert.Equal("SENT", record["status"].AsString));
    }

    [Fact]
    public async Task AnEventThatIsPublishedTwice_IsSentOnce()
    {
        var sender = new ScriptedSender(NotificationChannel.Sms);
        await using var worker = new TestWorker(shared, TestWorker.NewName(), sender);
        await worker.StartAsync();
        var copy = new EventMessage("event-1", "BOOKING_CONFIRMED", new Dictionary<string, string> { ["bookingId"] = "b1" }).ToBytes();

        await worker.PutInQueue(copy);
        await worker.PutInQueue(copy);
        await worker.PutInQueue(new EventMessage("event-2", "BOOKING_CONFIRMED", new Dictionary<string, string> { ["bookingId"] = "last" }).ToBytes());

        await Eventually.IsTrue(() => Task.FromResult(sender.Messages.Any(message => message.Text == "last")));
        Assert.Single(sender.Messages, message => message.Text == "b1");
    }

    [Fact]
    public async Task WhenTheQueueIsDown_TheBookingWorksAndTheMessageGoesOutAfterRecovery()
    {
        await using var dependencies = new Dependencies();
        await dependencies.InitializeAsync();
        await using var worker = new TestWorker(dependencies, TestWorker.NewName());
        await worker.StartAsync();
        await worker.Confirm(BookingId(1));
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Count == 2);

        await RabbitControl(dependencies, "stop_app");
        await worker.Confirm(BookingId(2));
        await Eventually.IsTrue(async () => (await worker.All("outbox")).Any(record => record["attempts"].AsInt32 > 1));
        Assert.Equal(2, (await worker.All("fakeMessages")).Count);

        await RabbitControl(dependencies, "start_app");
        await Eventually.IsTrue(async () => await worker.OutboxIsAll("SENT") && (await worker.All("fakeMessages")).Count == 4);
    }

    [Fact]
    public async Task MessagesThatAlwaysFail_AreTriedSixTimesAndThenInTheDeadLetterQueue()
    {
        var sender = new ScriptedSender(NotificationChannel.Sms) { Answer = () => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE")) };
        await using var worker = new TestWorker(shared, TestWorker.NewName(), sender);
        await worker.StartAsync();

        // Many, so that one worker handles several at the same time.
        var bookings = Enumerable.Range(1, 20).Select(BookingId).ToList();
        foreach (var booking in bookings)
        {
            await worker.Confirm(booking);
        }

        await Eventually.IsTrue(() => worker.OutboxIsAll("FAILED"));
        Assert.Equal(20 * 6, sender.Messages.Count);
        var dead = new List<string>();
        while (await worker.TakeDead() is { } message)
        {
            dead.Add(EventMessage.Read(message.Body.Span)!.Ids["bookingId"]);
        }

        Assert.Equal(bookings.Order(), dead.Order());
    }

    [Fact]
    public async Task AWhatsappThatDoesNotArrive_BecomesAnSms()
    {
        var (whatsapp, sms) = (new ScriptedSender(NotificationChannel.Whatsapp), new ScriptedSender(NotificationChannel.Sms));
        await using var worker = new TestWorker(shared, TestWorker.NewName(), sms, typeof(WhatsappPlanner), whatsapp: whatsapp);
        await worker.StartAsync();
        await worker.Confirm(BookingId(1));
        await Eventually.IsTrue(async () => (await worker.All("notifications")).Count(record => record["status"] == "SENT") == 2);
        Assert.Empty(sms.Messages);

        // As if two minutes have passed.
        await worker.Services.GetRequiredService<IMongoDatabase>().GetCollection<BsonDocument>("notifications").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("channel", "WHATSAPP"),
            Builders<BsonDocument>.Update.Set("fallbackAt", DateTime.UtcNow),
            cancellationToken: TestContext.Current.CancellationToken);

        await Eventually.IsTrue(async () => sms.Messages.Count == 1 && await worker.OutboxIsAll("SENT"));
        Assert.Single(whatsapp.Messages);
        Assert.Equal(
            [("EMAIL", "SENT"), ("SMS", "SENT"), ("WHATSAPP", "FAILED")],
            (await worker.All("notifications")).Select(record => (record["channel"].AsString, record["status"].AsString)).Order());
    }

    [Fact]
    public async Task AnEventThatNobodyKnows_AndABodyThatIsNotAnEvent_GoToTheDeadLetterQueueAtOnce()
    {
        await using var worker = new TestWorker(shared, TestWorker.NewName());
        await worker.StartAsync();

        await worker.Confirm(BookingId(1), "UNKNOWN_EVENT");
        await Eventually.IsTrue(() => worker.OutboxIsAll("FAILED"));
        Assert.NotNull(await worker.TakeDead());

        await worker.PutInQueue("not an event"u8.ToArray());
        var body = "";
        await Eventually.IsTrue(async () =>
        {
            body = await worker.TakeDead() is { } dead ? Encoding.UTF8.GetString(dead.Body.Span) : "";
            return body.Length > 0;
        });
        Assert.Equal("not an event", body);
    }

    // The text of an ObjectId.
    private static string BookingId(int number) => number.ToString("x24", CultureInfo.InvariantCulture);

    private static async Task RabbitControl(Dependencies dependencies, string command)
    {
        var result = await dependencies.Rabbit.ExecAsync(["rabbitmqctl", command], TestContext.Current.CancellationToken);
        Assert.Equal(0, result.ExitCode);
    }

    private sealed class WhatsappPlanner : INotificationPlanner
    {
        private readonly TestBookingPlanner _planner = new() { PhoneChannel = NotificationChannel.Whatsapp };

        public string EventType => _planner.EventType;

        public Task<IReadOnlyList<PlannedNotification>> PlanAsync(IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken) =>
            _planner.PlanAsync(ids, cancellationToken);
    }
}
