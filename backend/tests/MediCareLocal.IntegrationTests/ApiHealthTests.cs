using System.Net;
using DotNet.Testcontainers.Containers;

namespace MediCareLocal.IntegrationTests;

public sealed class ApiHealthTests(SharedDependencies shared)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Live_and_ready_answer_200_when_everything_runs()
    {
        await using var api = new ApiFactory(shared.Settings);
        using var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await Get(client, "/health/live"));
        Assert.Equal(HttpStatusCode.OK, await Get(client, "/health/ready"));
    }

    [Fact]
    public Task Without_MongoDB_ready_is_503_and_live_is_200() => ReadyFollows(d => d.Mongo);

    [Fact]
    public Task Without_RabbitMQ_ready_is_503_and_live_is_200() => ReadyFollows(d => d.Rabbit);

    [Theory]
    [InlineData("Mongo:ConnectionString", null)]
    [InlineData("Mongo:ConnectionString", "mongo//user:top-secret@host")]
    [InlineData("Mongo:Database", null)]
    [InlineData("Rabbit:Uri", null)]
    [InlineData("Rabbit:Uri", "http://user:top-secret@host")]
    public async Task A_wrong_setting_stops_startup_and_names_the_setting_only(string key, string? value)
    {
        var settings = shared.Settings;
        settings[key] = value;
        await using var api = new ApiFactory(settings);

        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient()).ToString();

        Assert.Contains(key, error, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret", error, StringComparison.Ordinal);
    }

    // First the container hangs, then it comes back, then it stops for good.
    private static async Task ReadyFollows(Func<Dependencies, IContainer> pick)
    {
        await using var dependencies = new Dependencies();
        await dependencies.InitializeAsync();
        await using var api = new ApiFactory(dependencies.Settings);
        using var client = api.CreateClient();
        var container = pick(dependencies);
        Assert.Equal(HttpStatusCode.OK, await Get(client, "/health/ready"));

        await container.PauseAsync(Cancel);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Get(client, "/health/ready"));
        Assert.Equal(HttpStatusCode.OK, await Get(client, "/health/live"));

        await container.UnpauseAsync(Cancel);
        await Eventually.IsTrue(async () => await Get(client, "/health/ready") == HttpStatusCode.OK);

        await container.StopAsync(Cancel);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Get(client, "/health/ready"));
        Assert.Equal(HttpStatusCode.OK, await Get(client, "/health/live"));
    }

    private static async Task<HttpStatusCode> Get(HttpClient client, string path)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Cancel);
        return response.StatusCode;
    }
}
