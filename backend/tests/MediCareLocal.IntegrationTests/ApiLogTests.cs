using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain.Auth;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Bookings;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests;

/// <summary>Runs alone, because the console belongs to the whole process.</summary>
[Collection(nameof(ApiLogTests))]
[CollectionDefinition(nameof(ApiLogTests), DisableParallelization = true)]
public sealed class ApiLogTests(SharedDependencies shared) : IAsyncLifetime
{
    private static readonly object Patient = new { name = "Asha Rao", phone = "+919876543210", email = "asha@example.com" };

    private readonly ApiFactory _api = new(shared.Settings) { WithTestControllers = true };
    private HttpClient _client = null!;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task TraceId_LinksTheErrorTheLogAndTheAuditRecord()
    {
        using var console = new ConsoleCapture();
        using var failed = await _client.GetAsync(Address("/probe/throw"), Cancel);
        using var saved = await _client.PostAsJsonAsync(Address("/probe/patient"), Patient, Cancel);
        var traceId = (await ApiErrorTests.ReadError(failed, HttpStatusCode.InternalServerError, "INTERNAL_ERROR")).GetProperty("traceId").GetString();
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);

        var lines = console.Lines();
        Assert.Contains(lines, line => IsTrace(line, traceId!) && line.TryGetProperty("@x", out _));

        using var mongo = new MongoClient(shared.Settings["Mongo:ConnectionString"]);
        var audits = await mongo.GetDatabase(shared.Settings["Mongo:Database"]).GetCollection<BsonDocument>("auditLogs")
            .Find(audit => audit["action"] == "PATIENT_CREATED").ToListAsync(Cancel);
        Assert.Contains(audits, audit => lines.Any(line => IsTrace(line, audit["traceId"].AsString)));
        Assert.All(audits, audit => Assert.Equal("ANONYMOUS", audit["actorType"].AsString));
    }

    [Fact]
    public async Task Logs_AreJsonWithoutNamePhoneOrEmail()
    {
        using var console = new ConsoleCapture();
        using var saved = await _client.PostAsJsonAsync(Address("/probe/patient?phone=9876543210"), Patient, Cancel);
        using var failed = await _client.GetAsync(Address("/probe/throw"), Cancel);

        var lines = console.Lines();

        Assert.Contains(lines, line => line.GetProperty("@m").GetString()!.StartsWith("Saved ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.TryGetProperty("RequestPath", out var path) && path.GetString() == "/probe/patient");
        Assert.All(
            ["Asha", "9876543210", "asha@example.com"],
            personal => Assert.DoesNotContain(personal, string.Join('\n', lines), StringComparison.Ordinal));
    }

    /// <summary>QA-INFRA-03: from the login to the serial number.</summary>
    [Fact]
    public async Task Logs_OfAFullBooking_HaveNoNamePhoneEmailOrToken()
    {
        const string phone = "+916000000077";
        var database = _api.Services.GetRequiredService<IMongoDatabase>();
        var owner = TenantOwner.New(UserRole.Patient);
        await TenantCases.SaveActiveLink(database, owner);
        var (slotId, _) = await BookingData.SaveHeldSlot(database, owner);
        await database.GetCollection<BsonDocument>("slots").UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(slotId)), Builders<BsonDocument>.Update.Set("status", "OPEN"), cancellationToken: Cancel);

        using var console = new ConsoleCapture();
        using var asked = await _client.PostAsJsonAsync(Address("/api/v1/auth/otp"), new { phone }, Cancel);
        var sms = await database.GetCollection<BsonDocument>("fakeMessages").Find(new BsonDocument("to", phone)).SingleAsync(Cancel);
        var login = new
        {
            challengeId = (await Body(asked)).GetProperty("challengeId").GetString(),
            code = sms["text"].AsString[..6],
            profile = new { name = "Asha Rao", email = "asha@example.com", adultConfirmed = true, noticeVersion = ConsentNotices.CurrentVersion, whatsappConsent = false },
        };
        using var verified = await _client.PostAsJsonAsync(Address("/api/v1/auth/otp/verify"), login, Cancel);
        var accessToken = (await Body(verified)).GetProperty("accessToken").GetString()!;
        using var held = await _client.PostAsync(Address($"/api/v1/slots/{slotId}/hold"), content: null, Cancel);
        var holdToken = (await Body(held)).GetProperty("holdToken").GetString()!;
        using var confirm = new HttpRequestMessage(HttpMethod.Post, Address("/api/v1/bookings"))
        {
            Content = JsonContent.Create(new { slotId, holdToken, bookingFor = "SELF" }),
        };
        confirm.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        confirm.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var confirmed = await _client.SendAsync(confirm, Cancel);
        var lines = console.Lines();

        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
        Assert.Contains(lines, line => line.TryGetProperty("RequestPath", out var path) && path.GetString() == "/api/v1/bookings");
        Assert.All(
            ["Asha", phone[3..], "asha@example.com", holdToken, accessToken],
            secret => Assert.DoesNotContain(secret, string.Join('\n', lines), StringComparison.Ordinal));
    }

    private static Task<JsonElement> Body(HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>(Cancel);

    private static bool IsTrace(JsonElement line, string traceId) =>
        line.TryGetProperty("@tr", out var trace) && trace.GetString() == traceId;

    private static Uri Address(string path) => new(path, UriKind.Relative);

    /// <summary>Reads what the process writes to the console.</summary>
    private sealed class ConsoleCapture : IDisposable
    {
        private readonly TextWriter _before = Console.Out;
        private readonly StringWriter _written = new();

        public ConsoleCapture() => Console.SetOut(TextWriter.Synchronized(_written));

        public List<JsonElement> Lines()
        {
            Console.SetOut(_before);
            return [.. _written.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => JsonDocument.Parse(line).RootElement)];
        }

        public void Dispose()
        {
            Console.SetOut(_before);
            _written.Dispose();
        }
    }
}
