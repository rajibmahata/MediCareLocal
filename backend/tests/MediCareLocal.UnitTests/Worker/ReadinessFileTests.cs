using MediCareLocal.Worker.Health;

namespace MediCareLocal.UnitTests.Worker;

public sealed class ReadinessFileTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly SettableTime _time = new();
    private readonly ReadinessFile _file;

    public ReadinessFileTests() => _file = new ReadinessFile(_path, _time);

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Is_not_valid_before_the_worker_reports()
    {
        Assert.False(_file.IsValid());
    }

    [Fact]
    public void Is_valid_after_the_worker_reports()
    {
        _file.Renew();

        Assert.True(_file.IsValid());
    }

    [Fact]
    public void Is_not_valid_after_the_worker_removes_it()
    {
        _file.Renew();
        _file.Remove();

        Assert.False(_file.IsValid());
    }

    [Fact]
    public void Stops_being_valid_when_the_worker_no_longer_renews_it()
    {
        _file.Renew();
        _time.Now += ReadinessFile.ValidFor;

        Assert.False(_file.IsValid());
    }

    [Fact]
    public void Stays_valid_while_the_worker_renews_it()
    {
        _file.Renew();
        _time.Now += ReadinessFile.ValidFor;
        _file.Renew();

        Assert.True(_file.IsValid());
    }

    private sealed class SettableTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
