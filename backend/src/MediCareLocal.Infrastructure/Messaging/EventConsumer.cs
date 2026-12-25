using MediCareLocal.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>
/// Takes events from the queue and has them delivered. An event is acknowledged only after its
/// result is saved and, when needed, its next try is stored. A crash before that brings it back.
/// </summary>
internal sealed partial class EventConsumer(
    NotificationQueues queues,
    OutboxStore outbox,
    IServiceScopeFactory scopes,
    IOptions<NotificationQueueOptions> options,
    ILogger<EventConsumer> logger)
    : BackgroundService
{
    /// <summary>How many events one worker handles at the same time. It is the prefetch limit too.</summary>
    private const ushort AtOnce = 8;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                LogStopped(e);
            }

            await Task.Delay(options.Value.RecoverAfter, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>Runs until the worker stops, or throws when the channel is lost or an event cannot be finished.</summary>
    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        await using var channel = await queues.OpenAsync(AtOnce, stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: AtOnce, global: false, stoppingToken);

        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, reason) =>
        {
            ended.TrySetException(new InvalidOperationException($"The channel closed: {reason.ReplyText}"));
            return Task.CompletedTask;
        };

        using var slots = new SemaphoreSlim(AtOnce);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            // After the end, events that were already fetched stay unacknowledged, and so go back to the queue.
            if (ended.Task.IsCompleted || stoppingToken.IsCancellationRequested || !await slots.WaitAsync(0, CancellationToken.None))
            {
                return;
            }

            try
            {
                await HandleAsync(channel, delivery);
            }
            catch (Exception e)
            {
                ended.TrySetException(e);
            }
            finally
            {
                slots.Release();
            }
        };
        await channel.BasicConsumeAsync(queues.Work, autoAck: false, consumer, stoppingToken);

        try
        {
            await ended.Task.WaitAsync(stoppingToken);
        }
        finally
        {
            // A message that is being sent now must be saved, or a person can get it twice.
            for (var slot = 0; slot < AtOnce; slot++)
            {
                await slots.WaitAsync(CancellationToken.None);
            }
        }
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery)
    {
        // The client uses the memory again after this method.
        var body = delivery.Body.ToArray();
        var retry = NotificationQueues.RetryOf(delivery.BasicProperties);
        if (EventMessage.Read(body) is { } message)
        {
            var (queue, nextRetry) = await DeliverAsync(message, retry) switch
            {
                DeliveryOutcome.Retry => (queues.ForRetry(retry + 1), retry + 1),
                DeliveryOutcome.LookAgain => (queues.ForLookAgain(), retry),
                DeliveryOutcome.GiveUp => (queues.Dead, retry),
                _ => (null, retry),
            };
            if (queue is not null)
            {
                await NotificationQueues.PublishAsync(channel, queue, body, nextRetry, CancellationToken.None);
            }

            if (queue == queues.Dead)
            {
                await outbox.MarkFailedAsync(message.EventId, message.Attempt, CancellationToken.None);
                LogDead(message.EventId, message.Type);
            }
        }
        else
        {
            await NotificationQueues.PublishAsync(channel, queues.Dead, body, retry, CancellationToken.None);
            LogUnreadable();
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
    }

    private async Task<DeliveryOutcome> DeliverAsync(EventMessage message, int retry)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<DeliverEvent>().RunAsync(
                new DeliverEventCommand(message.EventId, message.Type, message.Ids, retry), CancellationToken.None);
        }
        catch (Exception e)
        {
            LogFailed(e, message.EventId, message.Type);
            return DeliveryOutcome.Retry;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Event {EventId} of type {EventType} failed and is tried again")]
    private partial void LogFailed(Exception exception, string eventId, string eventType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Event {EventId} of type {EventType} is in the dead letter queue")]
    private partial void LogDead(string eventId, string eventType);

    [LoggerMessage(Level = LogLevel.Error, Message = "A message that is not an event is in the dead letter queue")]
    private partial void LogUnreadable();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The connection to the queue is lost. It is opened again")]
    private partial void LogStopped(Exception exception);
}
