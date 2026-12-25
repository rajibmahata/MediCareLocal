using System.Diagnostics;
using MediCareLocal.Application.Search;

namespace MediCareLocal.Worker;

/// <summary>
/// Brings the ranking of all doctors up to date every 10 minutes. A review changes the score of its own doctor at
/// once, and here the average of the platform follows for all others.
/// </summary>
public sealed partial class RankingRefresher(IServiceScopeFactory scopes, TimeProvider time, ILogger<RankingRefresher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RefreshAsync(stoppingToken);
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

    /// <summary>One round over all doctors.</summary>
    /// <returns>How many scores have changed.</returns>
    public async Task<int> RefreshAsync(CancellationToken stoppingToken)
    {
        // The logs and the audit records of this round get the same trace id.
        using var activity = new Activity(nameof(RankingRefresher)).Start();
        await using var scope = scopes.CreateAsyncScope();
        var changed = await scope.ServiceProvider.GetRequiredService<RefreshRankingHandler>().HandleAsync(stoppingToken);
        if (changed > 0)
        {
            LogChanged(changed);
        }

        return changed;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Changed the ranking score of {Count} doctors")]
    private partial void LogChanged(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "The ranking cannot be refreshed. The next round tries again")]
    private partial void LogFailed(Exception exception);
}
