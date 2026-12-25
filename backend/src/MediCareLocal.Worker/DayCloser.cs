using System.Diagnostics;
using MediCareLocal.Application.Bookings;

namespace MediCareLocal.Worker;

/// <summary>
/// Closes the bookings of a day that is over in India. It looks every 5 minutes instead of once at midnight, so a
/// worker that was down at midnight catches up.
/// </summary>
public sealed partial class DayCloser(IServiceScopeFactory scopes, TimeProvider time, ILogger<DayCloser> logger) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CloseAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(e);
            }
            catch (OperationCanceledException)
            {
                // The worker is stopping. The next one goes on.
            }

            await Task.Delay(Every, time, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>One round over all bookings that were left open.</summary>
    public async Task CloseAsync(CancellationToken stoppingToken)
    {
        // The logs and the audit records of this round get the same trace id.
        using var activity = new Activity(nameof(DayCloser)).Start();
        await using var scope = scopes.CreateAsyncScope();
        var closed = await scope.ServiceProvider.GetRequiredService<CloseDayHandler>().HandleAsync(stoppingToken);
        if (closed > 0)
        {
            LogClosed(closed);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Closed {Count} bookings of a day that is over")]
    private partial void LogClosed(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Bookings of a day that is over cannot be closed. The next round tries again")]
    private partial void LogFailed(Exception exception);
}
