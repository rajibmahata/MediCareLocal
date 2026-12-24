using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
