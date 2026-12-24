using MediCareLocal.Infrastructure.Messaging;
using MediCareLocal.Infrastructure.Mongo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Tag of the health checks that must pass before the process takes work.</summary>
    public const string ReadyTag = "ready";

    private static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Adds MongoDB, RabbitMQ and their health checks. Missing or wrong settings stop the
    /// process at startup, with a message that names the setting and never its value.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MongoOptions>()
            .Bind(configuration.GetSection(MongoOptions.Section))
            .Validate(o => o.HasValidConnectionString(), "Mongo:ConnectionString is missing or is not a MongoDB address.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Database), "Mongo:Database is missing.")
            .ValidateOnStart();

        services.AddOptions<RabbitOptions>()
            .Bind(configuration.GetSection(RabbitOptions.Section))
            .Validate(o => o.HasValidUri(), "Rabbit:Uri is missing or is not an amqp address.")
            .ValidateOnStart();

        services.AddSingleton<IMongoClient>(provider =>
            new MongoClient(provider.GetRequiredService<IOptions<MongoOptions>>().Value.ConnectionString));
        services.AddSingleton(provider =>
            provider.GetRequiredService<IMongoClient>()
                .GetDatabase(provider.GetRequiredService<IOptions<MongoOptions>>().Value.Database));
        services.AddSingleton<RabbitConnection>();

        services.AddHealthChecks()
            .AddCheck<MongoHealthCheck>("mongodb", tags: [ReadyTag], timeout: HealthCheckTimeout)
            .AddCheck<RabbitHealthCheck>("rabbitmq", tags: [ReadyTag], timeout: HealthCheckTimeout);

        return services;
    }
}
