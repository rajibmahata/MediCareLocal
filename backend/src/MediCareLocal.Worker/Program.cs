using MediCareLocal.Application;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Certificates;
using MediCareLocal.Infrastructure.Logging;
using MediCareLocal.Worker;
using MediCareLocal.Worker.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;

if (args is [ImportPinCodesCommand.Name, ..])
{
    return await ImportPinCodesCommand.RunAsync(args);
}

if (args is [RootAdminCommands.Create or RootAdminCommands.ResetTotp, ..])
{
    return await RootAdminCommands.RunAsync(args);
}

var builder = Host.CreateApplicationBuilder(args);
var readinessFile = ReadinessFile.FromConfiguration(builder.Configuration);

// Used by the container health check: is the worker that runs beside this process ready?
if (args.Contains("--health"))
{
    return readinessFile.IsValid() ? 0 : 1;
}

builder.Services.AddJsonLogging();
builder.Services.AddScoped<ICaller, WorkerCaller>();

// Registered before the health checks, so that it starts before them and stops after them.
builder.Services.AddSingleton(readinessFile);
builder.Services.AddSingleton<ReadinessReporter>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<ReadinessReporter>());
builder.Services.AddSingleton<IHealthCheckPublisher>(provider => provider.GetRequiredService<ReadinessReporter>());

// The first check opens the connections to MongoDB and RabbitMQ, and later checks keep trying.
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddStaffAccounts(builder.Configuration, builder.Environment.IsProduction());
builder.Services.AddCertificates(builder.Configuration);
builder.Services.AddNotificationDelivery();
builder.Services.AddCertificateCleaning();
builder.Services.AddWorkerUseCases();
builder.Services.AddHostedService<ScheduleFiller>();
builder.Services.AddHostedService<HoldSweeper>();
builder.Services.AddHostedService<RankingRefresher>();
builder.Services.AddHostedService<DayCloser>();
builder.Services.Configure<HealthCheckPublisherOptions>(options =>
{
    options.Delay = TimeSpan.Zero;
    options.Period = ReadinessFile.RenewEvery;
    options.Predicate = check => check.Tags.Contains(DependencyInjection.ReadyTag);
});

await builder.Build().RunAsync();
return 0;
