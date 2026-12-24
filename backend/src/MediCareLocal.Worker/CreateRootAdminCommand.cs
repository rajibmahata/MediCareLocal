using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Logging;

namespace MediCareLocal.Worker;

/// <summary>
/// <c>create-root-admin &lt;email&gt;</c> creates the first root admin and prints the link that sets the
/// password. The link goes to the terminal only, and never to the log.
/// </summary>
internal static class CreateRootAdminCommand
{
    public const string Name = "create-root-admin";

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 2)
        {
            await Console.Error.WriteLineAsync($"Usage: {Name} <email>");
            return 1;
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddJsonLogging();
        builder.Services.AddScoped<ICaller, WorkerCaller>();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddStaffAccounts(builder.Configuration, builder.Environment.IsProduction());
        builder.Services.AddScoped<CreateRootAdminHandler>();

        // Starting runs the migrations, so the unique index exists before the first write.
        using var host = builder.Build();
        await host.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        var result = await scope.ServiceProvider.GetRequiredService<CreateRootAdminHandler>().HandleAsync(new CreateRootAdmin(args[1]), stopping);
        await host.StopAsync(CancellationToken.None);
        if (!result.IsSuccess)
        {
            await Console.Error.WriteLineAsync($"No root admin was created. {result.Error.Message}");
            return 1;
        }

        Console.WriteLine($"""

            Open this link to choose the password of the root admin. Keep it secret.
            {result.Value.Address}

            It works once, until {result.Value.ExpiresAt:yyyy-MM-dd HH:mm} UTC. Run the command again for a new link.
            """);
        return 0;
    }
}
