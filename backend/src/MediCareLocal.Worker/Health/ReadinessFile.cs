namespace MediCareLocal.Worker.Health;

/// <summary>
/// How the running worker tells <c>--health</c>, which is a separate process, that it is ready.
/// The worker renews the file while it is ready and removes it when it is not. A file that is
/// no longer renewed does not count, so a worker that hangs or was killed is not ready.
/// </summary>
public sealed class ReadinessFile(string path, TimeProvider time)
{
    public static readonly TimeSpan RenewEvery = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan ValidFor = TimeSpan.FromSeconds(20);

    public static ReadinessFile FromConfiguration(IConfiguration configuration) =>
        new(
            configuration["Health:File"] ?? Path.Combine(Path.GetTempPath(), "medicarelocal-worker.ready"),
            TimeProvider.System);

    public void Renew()
    {
        File.WriteAllBytes(path, []);
        File.SetLastWriteTimeUtc(path, time.GetUtcNow().UtcDateTime);
    }

    public void Remove() => File.Delete(path);

    // A missing file has a last write time in the year 1601, so it is never valid.
    public bool IsValid() => time.GetUtcNow().UtcDateTime - File.GetLastWriteTimeUtc(path) < ValidFor;
}
