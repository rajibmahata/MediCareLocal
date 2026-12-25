using System.Net;
using System.Security.Cryptography;
using System.Text;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Notifications;

/// <summary>What the provider tells us about a message, through HTTP.</summary>
public sealed class MessagingWebhookTests : IAsyncLifetime
{
    private const string Secret = "webhook-secret-that-only-the-tests-use";
    private const string Delivered = """{"reports":[{"messageId":"whatsapp-1","status":"DELIVERED"}]}""";

    private readonly SharedDependencies _shared;
    private readonly string _name = TestWorker.NewName();
    private readonly ApiFactory _api;
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;

    public MessagingWebhookTests(SharedDependencies shared)
    {
        _shared = shared;
        _api = Api(Secret);
    }

    public static TheoryData<string?> BadSignatures =>
    [
        (string?)null,
        "",
        "sha256=",
        "sha256=not-hex",
        "sha256=" + new string('0', 64),
        Sign(Delivered, "another-secret-that-is-long-enough-12"),
        Sign(Delivered + " ", Secret),
        Sign(Delivered, Secret)["sha256=".Length..],
    ];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        await _database.GetCollection<NotificationDocument>(NotificationDocument.Collection).InsertOneAsync(
            new NotificationDocument
            {
                EventId = "event-1",
                RecipientType = RecipientType.Patient,
                RecipientId = ObjectId.Parse(TestBookingPlanner.PatientId),
                Channel = NotificationChannel.Whatsapp,
                Status = NotificationStatus.Sent,
                ProviderMessageId = "whatsapp-1",
                Attempts = [new NotificationAttempt { At = DateTime.UtcNow }],
                FallbackAt = DateTime.UtcNow.AddMinutes(2),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_name, CancellationToken.None);
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [Theory]
    [InlineData("DELIVERED", "DELIVERED")]
    [InlineData("READ", "DELIVERED")]
    [InlineData("FAILED", "FAILED")]
    [InlineData("SENT", "SENT")]
    public async Task Report_WithASignature_ChangesTheRecord(string reported, string stored)
    {
        Assert.Equal(HttpStatusCode.NoContent, await Post(_client, Delivered.Replace("DELIVERED", reported, StringComparison.Ordinal)));

        Assert.Equal(stored, await Status());
    }

    [Theory]
    [MemberData(nameof(BadSignatures))]
    public async Task Report_WithoutAGoodSignature_Is401AndChangesNothing(string? signature)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await Post(_client, Delivered, signature));

        Assert.Equal("SENT", await Status());
    }

    [Fact]
    public async Task Report_ThatIsTooLarge_IsRefusedAlsoWithASignature()
    {
        var large = Delivered + new string(' ', 256 * 1024);

        Assert.Equal(HttpStatusCode.Unauthorized, await Post(_client, large, Sign(large, Secret)));

        Assert.Equal("SENT", await Status());
    }

    [Fact]
    public async Task Report_WhenNoSecretIsSet_IsAlwaysRefused()
    {
        await using var api = Api(secret: "");
        using var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await Post(client, Delivered, Sign(Delivered, "")));

        Assert.Equal("SENT", await Status());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"reports":"none"}""")]
    [InlineData("""{"reports":[1,null,{},{"messageId":5,"status":"DELIVERED"},{"messageId":"whatsapp-1","status":{}}]}""")]
    [InlineData("""{"reports":[{"messageId":"unknown","status":"DELIVERED"}]}""")]
    public async Task Report_ThatSaysNothingWeKnow_IsAcceptedAndChangesNothing(string body)
    {
        Assert.Equal(HttpStatusCode.NoContent, await Post(_client, body));

        Assert.Equal("SENT", await Status());
    }

    private static string Sign(string body, string secret) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)));

    private static Task<HttpStatusCode> Post(HttpClient client, string body) => Post(client, body, Sign(body, Secret));

    private static async Task<HttpStatusCode> Post(HttpClient client, string body, string? signature)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/messaging")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (signature is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Signature-256", signature);
        }

        using var response = await client.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private ApiFactory Api(string secret)
    {
        var settings = _shared.Settings;
        settings["Mongo:Database"] = _name;
        settings["Messaging:WebhookSecret"] = secret;
        return new ApiFactory(settings);
    }

    private async Task<string> Status() =>
        (await _database.GetCollection<BsonDocument>(NotificationDocument.Collection)
            .Find(FilterDefinition<BsonDocument>.Empty).SingleAsync(Cancel))["status"].AsString;
}
