using MediCareLocal.Api.Contract;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Logging;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddJsonLogging();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICaller, HttpCaller>();
builder.Services.AddCallerAddress();
builder.Services.AddErrors();
builder.Services.AddRateLimits();
builder.Services.AddControllers();
builder.Services.AddApiDescription();

var app = builder.Build();

app.UseForwardedHeaders();

// One line for each request. Health checks run all the time, so only their failures are logged.
app.UseSerilogRequestLogging(options => options.GetLevel = (context, _, _) =>
    context.Response.StatusCode >= StatusCodes.Status500InternalServerError ? LogEventLevel.Error
    : context.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Debug
    : LogEventLevel.Information);
app.UseErrors();
app.UseRateLimiter();

// Live: the process answers. Ready: MongoDB and RabbitMQ answer too, otherwise 503.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(DependencyInjection.ReadyTag),
});

app.MapControllers();

// What the API really offers, for the contract check. Never public.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

await app.RunAsync();
