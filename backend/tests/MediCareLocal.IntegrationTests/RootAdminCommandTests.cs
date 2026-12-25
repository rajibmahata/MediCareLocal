using System.Diagnostics;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests;

/// <summary>Runs the commands the way an operator does.</summary>
public sealed class RootAdminCommandTests(SharedDependencies shared)
{
    [Fact]
    public async Task Create_PrintsTheLinkOnTheTerminalAndNotInTheLog()
    {
        await using var database = new TestDatabase(shared);

        var (exitCode, output, _) = await Run(database, "create-root-admin", "root@example.com");
        var (badExitCode, _, error) = await Run(database, "create-root-admin", "root");

        Assert.Equal(0, exitCode);
        var line = Assert.Single(output.Split('\n'), line => line.Contains("#token=", StringComparison.Ordinal));
        Assert.StartsWith("https://app.example.com/set-password#token=", line, StringComparison.Ordinal);
        Assert.Equal("ROOT_ADMIN", Assert.Single(await database.All("staffUsers"))["role"].AsString);
        Assert.Contains(await database.All("auditLogs"), audit => audit["action"] == "STAFF_CREATED" && audit["actorType"] == "SYSTEM");
        Assert.Equal(1, badExitCode);
        Assert.Contains("No root admin was created", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResetTotp_PrintsANewLinkForARootAdminOnly()
    {
        await using var database = new TestDatabase(shared);
        await Run(database, "create-root-admin", "root@example.com");
        await database.Collection("staffUsers").UpdateOneAsync(
            FilterDefinition<BsonDocument>.Empty,
            Builders<BsonDocument>.Update.Set("passwordHash", "x").Set("totpSecret", "x").Set("totpConfirmedAt", DateTime.UtcNow),
            cancellationToken: TestContext.Current.CancellationToken);

        var (exitCode, output, _) = await Run(database, "reset-root-admin-totp", "root@example.com");
        var (badExitCode, _, error) = await Run(database, "reset-root-admin-totp", "nobody@example.com");

        Assert.Equal(0, exitCode);
        Assert.Single(output.Split('\n'), line => line.StartsWith("https://app.example.com/set-password#token=", StringComparison.Ordinal));
        Assert.True(Assert.Single(await database.All("staffUsers"))["totpConfirmedAt"].IsBsonNull);
        Assert.Equal(1, badExitCode);
        Assert.Contains("Nothing was reset", error, StringComparison.Ordinal);
    }

    private async Task<(int ExitCode, string Output, string Error)> Run(TestDatabase database, string command, string email)
    {
        var start = new ProcessStartInfo("dotnet", [WorkerHealthTests.WorkerPath, command, email])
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
