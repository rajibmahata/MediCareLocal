using Microsoft.Extensions.Diagnostics.HealthChecks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo;

/// <summary>Healthy when the primary node answers. Without a primary, nothing can be written.</summary>
internal sealed class MongoHealthCheck(IMongoDatabase database) : IHealthCheck
{
    private static readonly BsonDocument Ping = new("ping", 1);

    // An exception or a timeout is reported as unhealthy by the health check service.
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await database.RunCommandAsync<BsonDocument>(Ping, ReadPreference.Primary, cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
