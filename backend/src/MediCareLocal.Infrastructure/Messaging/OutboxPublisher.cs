using MediCareLocal.Infrastructure.Mongo.Transactions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>
/// Moves events from the outbox to the queue. A crash between the confirm and the mark publishes an
/// event twice, and the consumer handles that.
/// </summary>
internal sealed partial class OutboxPublisher(
    OutboxStore outbox, NotificationQueues queues, IOptions<NotificationQueueOptions> options, ILogger<OutboxPublisher> logger)
    : BackgroundService
{
    private IChannel? _channel;
    private bool _wasDown;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await PublishNextAsync(stoppingToken))
                {
                    await Task.Delay(options.Value.PollEvery, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                // MongoDB does not answer. A lease that is left behind ends by itself.
                LogOutboxFailed(e);
                await Task.Delay(options.Value.RecoverAfter, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        await CloseChannelAsync();
    }

    /// <summary>False when there is nothing to do right now.</summary>
    private async Task<bool> PublishNextAsync(CancellationToken stoppingToken)
    {
        if (await outbox.TakeAsync(stoppingToken) is not { } taken)
        {
            return false;
        }

        // From here on the event is finished properly, also when the worker is stopping.
        if (await TryPublishAsync(taken))
        {
            await outbox.MarkSentAsync(taken, CancellationToken.None);
            return true;
        }

        await outbox.ReleaseAsync(taken, options.Value.RecoverAfter, CancellationToken.None);
        return false;
    }

    private async Task<bool> TryPublishAsync(OutboxDocument taken)
    {
        // The whole publish fits in the lease, also with a broker that does not answer.
        using var timeout = new CancellationTokenSource(OutboxStore.Lease / 2);
        try
        {
            _channel ??= await queues.OpenAsync(consumers: 1, timeout.Token);
            var message = new EventMessage(
                taken.EventId, taken.Type, taken.Payload.ToDictionary(id => id.Name, id => id.Value.ToString()!), taken.Attempts);
            await NotificationQueues.PublishAsync(_channel, queues.Work, message.ToBytes(), retry: 0, timeout.Token);
            _wasDown = false;
            return true;
        }
        catch (Exception e)
        {
            // One line when it starts, and not one for each event while the queue is down.
            if (!_wasDown)
            {
                LogPublishFailed(e, taken.EventId);
                _wasDown = true;
            }

            await CloseChannelAsync();
            return false;
        }
    }

    private async Task CloseChannelAsync()
    {
        if (_channel is { } channel)
        {
            _channel = null;
            try
            {
                await channel.DisposeAsync();
            }
            catch (Exception e)
            {
                LogCloseFailed(e);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The queue did not take event {EventId}. Events wait in the outbox until it does")]
    private partial void LogPublishFailed(Exception exception, string eventId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The outbox cannot be read or updated")]
    private partial void LogOutboxFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A channel did not close properly")]
    private partial void LogCloseFailed(Exception exception);
}
