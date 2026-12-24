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
    public void IsValid_BeforeTheFirstReport_IsFalse()
    {
        Assert.False(_file.IsValid());
    }

    [Fact]
    public void IsValid_AfterAReport_IsTrue()
    {
        _file.Renew();

        Assert.True(_file.IsValid());
    }

    [Fact]
    public void IsValid_AfterRemoval_IsFalse()
    {
        _file.Renew();
        _file.Remove();

        Assert.False(_file.IsValid());
    }

    [Fact]
    public void IsValid_WhenNoLongerRenewed_IsFalse()
    {
        _file.Renew();
        _time.Now += ReadinessFile.ValidFor;

        Assert.False(_file.IsValid());
    }

    [Fact]
    public void IsValid_WhileRenewed_StaysTrue()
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
