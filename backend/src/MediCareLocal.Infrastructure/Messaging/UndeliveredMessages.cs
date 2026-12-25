using System.Diagnostics;
using MediCareLocal.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>Puts the event of a WhatsApp message that did not arrive back in the outbox, so that an SMS follows.</summary>
internal sealed partial class UndeliveredMessages(
    IServiceScopeFactory scopes, IOptions<NotificationQueueOptions> options, ILogger<UndeliveredMessages> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // The audit records of this round get the same trace id.
                using var activity = new Activity(nameof(UndeliveredMessages)).Start();
                await using var scope = scopes.CreateAsyncScope();
                var count = await scope.ServiceProvider.GetRequiredService<IDeliveryReports>().FallBackAsync(stoppingToken);
                if (count > 0)
                {
                    LogNotDelivered(count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                LogFailed(e);
            }

            await Task.Delay(options.Value.LookForUndeliveredEvery, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} WhatsApp messages did not arrive in time. SMS messages follow")]
    private partial void LogNotDelivered(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Messages that did not arrive cannot be found. The next round tries again")]
    private partial void LogFailed(Exception exception);
}
