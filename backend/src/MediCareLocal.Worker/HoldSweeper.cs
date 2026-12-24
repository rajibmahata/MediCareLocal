using System.Diagnostics;
using MediCareLocal.Application.Bookings;

namespace MediCareLocal.Worker;

/// <summary>
/// Opens slots with an expired hold once a minute. Nothing waits for it, because an expired hold is free anyway.
/// </summary>
public sealed partial class HoldSweeper(IServiceScopeFactory scopes, TimeProvider time, ILogger<HoldSweeper> logger) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepAsync(stoppingToken);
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

    /// <summary>One round over all expired holds.</summary>
    public async Task SweepAsync(CancellationToken stoppingToken)
    {
        // The logs and the audit records of this round get the same trace id.
        using var activity = new Activity(nameof(HoldSweeper)).Start();
        await using var scope = scopes.CreateAsyncScope();
        var opened = await scope.ServiceProvider.GetRequiredService<FreeExpiredHoldsHandler>().HandleAsync(stoppingToken);
        if (opened > 0)
        {
            LogOpened(opened);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Opened {Count} slots with an expired hold")]
    private partial void LogOpened(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Expired holds cannot be opened. The next round tries again")]
    private partial void LogFailed(Exception exception);
}
