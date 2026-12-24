using System.Diagnostics;
using System.Reflection;

namespace MediCareLocal.IntegrationTests;

/// <summary>Runs the worker the way the container does: one process that works, and one that asks for its health.</summary>
public sealed class WorkerHealthTests : IDisposable
{
    private static readonly string WorkerPath = typeof(WorkerHealthTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "WorkerPath").Value!;

    private readonly string _readinessFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public void Dispose() => File.Delete(_readinessFile);

    [Fact]
    public async Task Health_is_0_only_while_the_worker_is_ready()
    {
        await using var dependencies = new Dependencies();
        await dependencies.InitializeAsync();
        Assert.Equal(1, await Health());

        using var worker = Start(dependencies.Settings);
        try
        {
            await Eventually.IsTrue(async () => await Health() == 0);

            await dependencies.Mongo.PauseAsync(TestContext.Current.CancellationToken);
            await Eventually.IsTrue(async () => await Health() == 1);

            await dependencies.Mongo.UnpauseAsync(TestContext.Current.CancellationToken);
            await Eventually.IsTrue(async () => await Health() == 0);

            await dependencies.Rabbit.StopAsync(TestContext.Current.CancellationToken);
            await Eventually.IsTrue(async () => await Health() == 1);
        }
        finally
        {
            worker.Kill();
        }
    }

    private async Task<int> Health()
    {
        using var process = Start([], "--health");
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return process.ExitCode;
    }

    private Process Start(Dictionary<string, string?> settings, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", [WorkerPath, .. arguments]);
        start.Environment["Health__File"] = _readinessFile;
        foreach (var (key, value) in settings)
        {
            start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;
        }

        return Process.Start(start)!;
    }
}
