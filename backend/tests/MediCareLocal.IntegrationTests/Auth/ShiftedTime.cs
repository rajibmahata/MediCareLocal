namespace MediCareLocal.IntegrationTests.Auth;

/// <summary>The real clock, moved by some minutes. Timers keep running at normal speed.</summary>
internal sealed class ShiftedTime : TimeProvider
{
    public TimeSpan Shift { get; set; }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
}
