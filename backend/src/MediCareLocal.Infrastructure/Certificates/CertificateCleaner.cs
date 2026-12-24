using System.Diagnostics;
using MediCareLocal.Application.Doctors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Certificates;

/// <summary>Deletes old certificates when the worker starts, and then every hour.</summary>
internal sealed partial class CertificateCleaner(
    IServiceScopeFactory scopes, IOptions<CertificateOptions> options, ILogger<CertificateCleaner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await CleanAsync(stoppingToken);
            await Task.Delay(options.Value.CleanEvery, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task CleanAsync(CancellationToken stoppingToken)
    {
        // Gives the audit records and the logs of this run the same trace id.
        using var activity = new Activity(nameof(CertificateCleaner)).Start();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var deleted = await scope.ServiceProvider.GetRequiredService<DeleteOldCertificatesHandler>().HandleAsync(stoppingToken);
            if (deleted > 0)
            {
                LogDeleted(deleted);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The worker stops. The next start looks again.
        }
        catch (Exception e)
        {
            // MongoDB or the disk does not answer. The next run tries again.
            LogFailed(e);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} old files were deleted")]
    private partial void LogDeleted(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Old files cannot be deleted. The next run tries again")]
    private partial void LogFailed(Exception exception);
}
