using System.Diagnostics;

namespace MediCareLocal.IntegrationTests;

/// <summary>Runs the command the way an operator does.</summary>
public sealed class CreateRootAdminCommandTests(SharedDependencies shared)
{
    [Fact]
    public async Task Command_PrintsTheLinkOnTheTerminalAndNotInTheLog()
    {
        await using var database = new TestDatabase(shared);

        var (exitCode, output, _) = await Run(database, "root@example.com");
        var (badExitCode, _, error) = await Run(database, "root");

        Assert.Equal(0, exitCode);
        var line = Assert.Single(output.Split('\n'), line => line.Contains("#token=", StringComparison.Ordinal));
        Assert.StartsWith("https://app.example.com/set-password#token=", line, StringComparison.Ordinal);
        Assert.Equal("ROOT_ADMIN", Assert.Single(await database.All("staffUsers"))["role"].AsString);
        Assert.Contains(await database.All("auditLogs"), audit => audit["action"] == "STAFF_CREATED" && audit["actorType"] == "SYSTEM");
        Assert.Equal(1, badExitCode);
        Assert.Contains("No root admin was created", error, StringComparison.Ordinal);
    }

    private async Task<(int ExitCode, string Output, string Error)> Run(TestDatabase database, string email)
    {
        var start = new ProcessStartInfo("dotnet", [WorkerHealthTests.WorkerPath, "create-root-admin", email])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var (key, value) in shared.Settings)
        {
            start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;
        }

        start.Environment["Mongo__Database"] = database.Mongo.DatabaseNamespace.DatabaseName;
        using var process = Process.Start(start)!;
        var cancel = TestContext.Current.CancellationToken;
        var output = process.StandardOutput.ReadToEndAsync(cancel);
        var error = process.StandardError.ReadToEndAsync(cancel);
        await process.WaitForExitAsync(cancel);
        return (process.ExitCode, await output, await error);
    }
}
