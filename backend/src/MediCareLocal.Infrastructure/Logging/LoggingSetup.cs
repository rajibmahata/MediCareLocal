using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;

namespace MediCareLocal.Infrastructure.Logging;

public static class LoggingSetup
{
    /// <summary>Sends all logs to the console as JSON, without personal data. Docker keeps them.</summary>
    public static IServiceCollection AddJsonLogging(this IServiceCollection services) =>
        services.AddSerilog(logging => logging
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.Console(new PrivateJsonFormatter()),
            // Each host has its own logger. Otherwise a host that stops silences the others, as in the tests.
            preserveStaticLogger: true);
}
