using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.IntegrationTests;

/// <summary>The real API. Its caller seems to be Nginx.</summary>
internal sealed class ApiFactory(IReadOnlyDictionary<string, string?> settings) : WebApplicationFactory<Program>
{
    /// <summary>Adds the controllers of this test project, such as <see cref="ProbeController"/>.</summary>
    public bool WithTestControllers { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            if (WithTestControllers)
            {
                services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);
            }

            services.AddSingleton<IStartupFilter, NginxAddress>();
        });
    }

    private sealed class NginxAddress : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((HttpContext context, RequestDelegate rest) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse("172.18.0.5");
                return rest(context);
            });
            next(app);
        };
    }
}
