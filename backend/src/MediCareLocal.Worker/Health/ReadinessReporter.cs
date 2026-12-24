using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MediCareLocal.Worker.Health;

/// <summary>Keeps the readiness file in step with the health checks, from start to stop.</summary>
internal sealed partial class ReadinessReporter(ReadinessFile file, ILogger<ReadinessReporter> logger)
    : IHealthCheckPublisher, IHostedService
{
    private bool? _wasReady;

    // A worker that was killed can leave a file behind.
    public Task StartAsync(CancellationToken cancellationToken)
    {
        file.Remove();
        return Task.CompletedTask;
    }

    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        var ready = report.Status == HealthStatus.Healthy;
        if (ready)
        {
            file.Renew();
        }
        else
        {
            file.Remove();
        }

        if (ready != _wasReady)
        {
            _wasReady = ready;
            if (ready)
            {
                LogReady();
            }
            else
            {
                LogNotReady(string.Join(", ", report.Entries.Where(e => e.Value.Status != HealthStatus.Healthy).Select(e => e.Key)));
            }
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        file.Remove();
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker is ready")]
    private partial void LogReady();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Worker is not ready, no answer from: {Checks}")]
    private partial void LogNotReady(string checks);
}
