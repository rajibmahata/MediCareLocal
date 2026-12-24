namespace MediCareLocal.IntegrationTests.Notifications;

internal sealed class MovableTime : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Pass(TimeSpan time) => _now += time;
}
