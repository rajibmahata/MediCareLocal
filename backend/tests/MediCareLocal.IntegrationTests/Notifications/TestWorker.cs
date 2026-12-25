using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Certificates;
using MediCareLocal.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using RabbitMQ.Client;

namespace MediCareLocal.IntegrationTests.Notifications;

/// <summary>
/// The services of the worker with the booking planner of the tests and short delays. Workers with
/// the same name share the database and the queues.
/// </summary>
internal sealed class TestWorker : IAsyncDisposable
{
    private readonly IHost _host;
    private readonly string _name;

    public TestWorker(
        Dependencies dependencies,
        string name,
        INotificationSender? sender = null,
        Type? planner = null,
        string? certificates = null,
        INotificationSender? whatsapp = null)
    {
        _name = name;
        var settings = dependencies.Settings;
        settings["Mongo:Database"] = name;
        settings["Certificates:Path"] = certificates ?? Path.Combine(settings["Certificates:Path"]!, name);
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Logging.ClearProviders();
        builder.Services.AddInfrastructure(builder.Configuration)
            .AddStaffAccounts(builder.Configuration, isProduction: false)
            .AddCertificates(builder.Configuration)
            .AddNotificationDelivery()
            .AddCertificateCleaning()
            .AddScoped<ICaller, TestDatabase.TestCaller>()
            .Configure<NotificationQueueOptions>(options =>
            {
                options.Queue = name;
                options.RetryDelays = [.. Enumerable.Repeat(TimeSpan.FromMilliseconds(50), NotificationRules.RetryDelays.Count)];
                options.LookAgainDelay = TimeSpan.FromMilliseconds(200);
                options.PollEvery = TimeSpan.FromMilliseconds(50);
                options.LookForUndeliveredEvery = TimeSpan.FromMilliseconds(50);
                options.RecoverAfter = TimeSpan.FromMilliseconds(500);
            });
        planner ??= typeof(TestBookingPlanner);
        if (planner != typeof(BookingConfirmedPlanner))
        {
            // An event has one planner, so this one takes the place of the real one.
            var real = builder.Services.Single(service => service.ImplementationType == typeof(BookingConfirmedPlanner));
            builder.Services.Remove(real);
            builder.Services.AddScoped(typeof(INotificationPlanner), planner);
        }

        if (sender is not null)
        {
            builder.Services.RemoveAll<INotificationSender>()
                .AddSingleton(sender)
                .AddSingleton(whatsapp ?? new ScriptedSender(NotificationChannel.Whatsapp))
                .AddSingleton<INotificationSender>(new ScriptedSender(NotificationChannel.Email));
        }

        _host = builder.Build();
    }

    public IServiceProvider Services => _host.Services;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private IMongoDatabase Mongo => _host.Services.GetRequiredService<IMongoDatabase>();

    public static string NewName() => $"test-{Guid.NewGuid():N}";

    public AsyncServiceScope NewScope() => _host.Services.CreateAsyncScope();

    public Task StartAsync() => _host.StartAsync(Cancel);

    /// <summary>Saves an event the way a use case does.</summary>
    public async Task Confirm(string bookingId, string type = "BOOKING_CONFIRMED")
    {
        await using var scope = _host.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().RunAsync(
            (transaction, _) =>
            {
                transaction.Audit(new AuditEntry(type, "booking", bookingId, "status"));
                transaction.Publish(new OutboxEvent(type, ("bookingId", bookingId)));
                return Task.FromResult(Result.Success(0));
            },
            Cancel);
        Assert.True(result.IsSuccess);
    }

    public Task<List<BsonDocument>> All(string collection) =>
        Mongo.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);

    public async Task<bool> OutboxIsAll(string status) => (await All("outbox")).All(record => record["status"] == status);

    /// <summary>Puts a message in the work queue, or takes one from the dead letter queue.</summary>
    public async Task PutInQueue(byte[] body)
    {
        await using var channel = await Queues.OpenAsync(1, Cancel);
        await NotificationQueues.PublishAsync(channel, Queues.Work, body, 0, Cancel);
    }

    public async Task<BasicGetResult?> TakeDead()
    {
        await using var channel = await Queues.OpenAsync(1, Cancel);
        return await channel.BasicGetAsync(Queues.Dead, autoAck: true, Cancel);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(CancellationToken.None);
        await Mongo.Client.DropDatabaseAsync(_name, CancellationToken.None);
        await ((IAsyncDisposable)_host).DisposeAsync();
    }

    private NotificationQueues Queues => _host.Services.GetRequiredService<NotificationQueues>();
}
