using System.Globalization;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>
/// The work queue, one waiting queue for each delay, and the dead letter queue. RabbitMQ moves a
/// message from a waiting queue back to the work queue when its time is over. The delay is part of
/// the name, because the settings of an existing queue cannot change.
/// </summary>
internal sealed class NotificationQueues(RabbitConnection rabbit, IOptions<NotificationQueueOptions> options)
{
    private const string RetryHeader = "retry";
    private static readonly TimeSpan ConfirmTimeout = TimeSpan.FromSeconds(10);

    public string Work => options.Value.Queue;

    public string Dead => $"{Work}.dead";

    /// <summary>Opens a channel with publisher confirms, and creates the queues that do not exist yet.</summary>
    public async Task<IChannel> OpenAsync(ushort consumers, CancellationToken cancellationToken)
    {
        var connection = await rabbit.GetAsync(cancellationToken);
        var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true,
                consumerDispatchConcurrency: consumers),
            cancellationToken);
        try
        {
            await DeclareAsync(channel, Work, null, cancellationToken);
            await DeclareAsync(channel, Dead, null, cancellationToken);
            foreach (var delay in options.Value.RetryDelays.Append(options.Value.LookAgainDelay).Distinct())
            {
                await DeclareAsync(
                    channel,
                    Waiting(delay),
                    new Dictionary<string, object?>
                    {
                        ["x-message-ttl"] = (long)delay.TotalMilliseconds,
                        ["x-dead-letter-exchange"] = "",
                        ["x-dead-letter-routing-key"] = Work,
                    },
                    cancellationToken);
            }

            return channel;
        }
        catch
        {
            await channel.DisposeAsync();
            throw;
        }
    }

    /// <summary>The queue where an event waits before this retry, or the dead letter queue when none is left.</summary>
    public string ForRetry(int retry) =>
        retry <= options.Value.RetryDelays.Count ? Waiting(options.Value.RetryDelays[retry - 1]) : Dead;

    public string ForLookAgain() => Waiting(options.Value.LookAgainDelay);

    /// <summary>Returns only when RabbitMQ has confirmed that it stored the message. Otherwise it throws.</summary>
    public static async Task PublishAsync(
        IChannel channel, string queue, ReadOnlyMemory<byte> body, int retry, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ConfirmTimeout);
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: queue,
            mandatory: true,
            basicProperties: new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                Headers = new Dictionary<string, object?> { [RetryHeader] = retry },
            },
            body: body,
            cancellationToken: timeout.Token);
    }

    public static int RetryOf(IReadOnlyBasicProperties properties) =>
        properties.Headers?.TryGetValue(RetryHeader, out var value) == true && value is int retry ? retry : 0;

    private string Waiting(TimeSpan delay) =>
        string.Create(CultureInfo.InvariantCulture, $"{Work}.wait-{delay.TotalSeconds}s");

    private static Task<QueueDeclareOk> DeclareAsync(
        IChannel channel, string queue, IDictionary<string, object?>? arguments, CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false, arguments, cancellationToken: cancellationToken);
}
