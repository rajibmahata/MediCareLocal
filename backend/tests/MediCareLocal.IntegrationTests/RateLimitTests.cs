using System.Net;

namespace MediCareLocal.IntegrationTests;

public sealed class RateLimitTests(SharedDependencies shared) : IAsyncLifetime
{
    private ApiFactory _api = null!;
    private HttpClient _client = null!;

    public ValueTask InitializeAsync()
    {
        var settings = shared.Settings;
        settings["RateLimits:search:Requests"] = "2";
        settings["RateLimits:search:Window"] = "00:10:00";
        _api = new ApiFactory(settings) { WithTestControllers = true };
        _client = _api.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Search_OverTheLimit_Is429WithRetryAfter()
    {
        using var first = await Search("203.0.113.1");
        using var second = await Search("203.0.113.1");
        using var third = await Search("203.0.113.1");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        await ApiErrorTests.ReadError(third, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.InRange(third.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromMinutes(9), TimeSpan.FromMinutes(10));
    }

    [Theory]
    [InlineData("203.0.113.2", "203.0.113.3", false)]
    [InlineData("2001:db8:1:1::1", "2001:db8:1:1::2", true)]
    [InlineData("2001:db8:2:1::1", "2001:db8:2:2::1", false)]
    public async Task Search_CountsAddressesOfOneCustomerTogether(string address, string other, bool together)
    {
        using var first = await Search(address);
        using var second = await Search(address);
        using var third = await Search(other);

        Assert.Equal(together ? HttpStatusCode.TooManyRequests : HttpStatusCode.NoContent, third.StatusCode);
    }

    private async Task<HttpResponseMessage> Search(string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/probe/search", UriKind.Relative));
        request.Headers.Add("X-Forwarded-For", address);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
