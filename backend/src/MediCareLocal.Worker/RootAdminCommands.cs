using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Logging;

namespace MediCareLocal.Worker;

/// <summary>
/// <c>create-root-admin &lt;email&gt;</c> creates the first root admin. <c>reset-root-admin-totp &lt;email&gt;</c>
/// is for a root admin who has lost the authenticator app. Both print the link that sets the password. The link
/// goes to the terminal only, and never to the log.
/// </summary>
internal static class RootAdminCommands
{
    public const string Create = "create-root-admin";
    public const string ResetTotp = "reset-root-admin-totp";

    public static async Task<int> RunAsync(string[] args)
    {
        if (args is not [var name, var email])
        {
            await Console.Error.WriteLineAsync($"Usage: {args[0]} <email>");
            return 1;
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddJsonLogging();
        builder.Services.AddScoped<ICaller, WorkerCaller>();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddStaffAccounts(builder.Configuration, builder.Environment.IsProduction());
        builder.Services.AddScoped<CreateRootAdminHandler>();
        builder.Services.AddScoped<ResetRootAdminTotpHandler>();

        // Starting runs the migrations, so the unique index exists before the first write.
        using var host = builder.Build();
        await host.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        var isReset = name == ResetTotp;
        var result = isReset
            ? await scope.ServiceProvider.GetRequiredService<ResetRootAdminTotpHandler>().HandleAsync(email, stopping)
            : await scope.ServiceProvider.GetRequiredService<CreateRootAdminHandler>().HandleAsync(new CreateRootAdmin(email), stopping);
        await host.StopAsync(CancellationToken.None);
        if (!result.IsSuccess)
        {
            await Console.Error.WriteLineAsync($"{(isReset ? "Nothing was reset." : "No root admin was created.")} {result.Error.Message}");
            return 1;
        }

        Console.WriteLine($"""

            Open this link to choose the password of the root admin. Keep it secret.
            {result.Value.Address}

            It works once, until {result.Value.ExpiresAt:yyyy-MM-dd HH:mm} UTC. {(isReset
                ? "After that, ask for a new password on the login page. Then log in and set up the authenticator app."
                : "Run the command again for a new link.")}
            """);
        return 0;
    }
}
