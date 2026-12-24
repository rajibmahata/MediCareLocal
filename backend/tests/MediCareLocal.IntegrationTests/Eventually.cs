namespace MediCareLocal.IntegrationTests;

internal static class Eventually
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(45);

    public static async Task IsTrue(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Limit);
        while (!await condition())
        {
            Assert.False(timeout.IsCancellationRequested, $"Not true after {Limit.TotalSeconds} seconds.");
            await Task.Delay(500, TestContext.Current.CancellationToken);
        }
    }
}
