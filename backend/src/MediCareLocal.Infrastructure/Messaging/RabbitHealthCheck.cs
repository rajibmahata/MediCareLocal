using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>
/// Healthy when the broker opens a channel. An open connection alone is not enough,
/// because a broker that hangs keeps its connections open.
/// </summary>
internal sealed class RabbitHealthCheck(RabbitConnection rabbit) : IHealthCheck
{
    // An exception or a timeout is reported as unhealthy by the health check service.
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connection = await rabbit.GetAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
