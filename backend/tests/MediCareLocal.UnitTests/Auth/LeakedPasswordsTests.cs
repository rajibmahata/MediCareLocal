using System.Net;
using MediCareLocal.Infrastructure.Auth;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediCareLocal.UnitTests.Auth;

public sealed class LeakedPasswordsTests
{
    // SHA-1 of "password" is 5BAA6 1E4C9B93F3F0682250B6CF8331B7EE68FD8.
    private const string Rest = "1E4C9B93F3F0682250B6CF8331B7EE68FD8";

    [Theory]
    [InlineData($"0018A45C4D1DEF81644B54AB7F969B88D65:3\r\n{Rest}:9659365\r\n", true)]
    [InlineData($"{Rest}:0\r\n", false)]
    [InlineData("0018A45C4D1DEF81644B54AB7F969B88D65:3", false)]
    public async Task Contains_ReadsTheListAndSendsOnlyFiveCharacters(string list, bool expected)
    {
        using var server = new Server(() => new HttpResponseMessage { Content = new StringContent(list) });

        Assert.Equal(expected, await Check(server));
        Assert.Equal("https://list.example/range/5BAA6", server.Address);
    }

    [Fact]
    public async Task Contains_WhenTheListIsDown_LetsThePasswordThrough()
    {
        using var down = new Server(() => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var slow = new Server(() => throw new TaskCanceledException());

        Assert.False(await Check(down));
        Assert.False(await Check(slow));
    }

    private static async Task<bool> Check(Server server)
    {
        using var client = new HttpClient(server, disposeHandler: false) { BaseAddress = new Uri("https://list.example/") };
        return await new LeakedPasswords(client, NullLogger<LeakedPasswords>.Instance)
            .ContainsAsync("password", TestContext.Current.CancellationToken);
    }

    private sealed class Server(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public string? Address { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Address = request.RequestUri!.ToString();
            return Task.FromResult(answer());
        }
    }
}
