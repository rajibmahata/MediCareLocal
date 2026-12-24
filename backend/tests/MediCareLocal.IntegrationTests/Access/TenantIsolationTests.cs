using System.Net.Http.Json;
using MediCareLocal.Domain;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit.Sdk;

namespace MediCareLocal.IntegrationTests.Access;

/// <summary>QA-AUTH-04: nobody reaches a record of another clinic, doctor or patient.</summary>
public sealed class TenantIsolationTests : IAsyncLifetime
{
    private static readonly TenantCase[] ProbeCases =
    [
        Probe("probeGet", StrangerGets.NotFound, (id, _) => Get($"records/{id}")),
        Probe("probeList", StrangerGets.OnlyTheirOwn, (_, _) => Get("records")),
        Probe("probeClose", StrangerGets.NotFound, (id, _) => Post($"records/{id}/close")),
        Probe("probeCloseInBody", StrangerGets.NotFound, (id, _) => Post("closings", new ProbeInput(id))),
        Probe("probeOwn", StrangerGets.OnlyTheirOwn, (_, _) => Get("own")),
    ];

    private static readonly TenantCase[] WrongCases =
    [
        Probe("leakyGet", StrangerGets.NotFound, (id, _) => Get($"leaky/{id}")),
        Probe("leakyList", StrangerGets.OnlyTheirOwn, (_, _) => Get("leaky")),
        Probe("leakyClose", StrangerGets.NotFound, (id, _) => Post($"leaky/{id}/close")),
        Probe("leakyOwn", StrangerGets.OnlyTheirOwn, (_, _) => Get("leaky-own")),
        Probe("leakyDoctor", StrangerGets.OnlyTheirOwn, (_, caller) => Get($"leaky-doctor/{caller.DoctorId}")),
        Probe("brokenGet", StrangerGets.NotFound, (id, _) => Get($"broken/{id}")),
        Probe("brokenClose", StrangerGets.OnlyTheirOwn, (_, _) => Post("broken/close")),

        // These cases are wrong themselves: the first calls another endpoint, and the second expects too little.
        Probe("probeGet", StrangerGets.NotFound, (id, _) => Get($"broken/{id}")),
        Probe("probeClose", StrangerGets.OnlyTheirOwn, (id, _) => Post($"records/{id}/close")),
    ];

    private readonly ApiFactory _api;

    public TenantIsolationTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        _api = new ApiFactory(settings) { WithTestControllers = true };
    }

    public static TheoryData<string> Operations => [.. ProbeCases.Concat(TenantCases.All).Select(tenantCase => tenantCase.Operation).Distinct()];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        var database = _api.Services.GetRequiredService<IMongoDatabase>();
        await database.Client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
        await _api.DisposeAsync();
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Endpoint_WhenCalledByAStranger_GivesAndChangesNothing(string operation)
    {
        foreach (var tenantCase in ProbeCases.Concat(TenantCases.All).Where(tenantCase => tenantCase.Operation == operation))
        {
            await TenantCheck.RunAsync(_api, tenantCase);
        }
    }

    [Theory]
    [InlineData("leakyGet", "a stranger got OK, not 404")]
    [InlineData("leakyList", "a stranger got data of the owner")]
    [InlineData("leakyClose", "a stranger changed data of the owner")]
    [InlineData("leakyOwn", "a stranger got data of the owner")]
    [InlineData("leakyDoctor", "a stranger got data of the owner")]
    [InlineData("brokenGet", "the owner got NotFound, so the case proves nothing")]
    [InlineData("brokenClose", "the owner changed nothing, so the case proves nothing")]
    [InlineData("probeGet", "is another endpoint")]
    [InlineData("probeClose", "the request names the record, so a stranger must get NotFound")]
    public async Task Check_WhenAnEndpointOrACaseIsWrong_SaysHow(string operation, string expected)
    {
        var tenantCase = WrongCases.Single(wrong => wrong.Operation == operation);

        var failure = await Assert.ThrowsAnyAsync<XunitException>(() => TenantCheck.RunAsync(_api, tenantCase));

        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    private static TenantCase Probe(string operation, StrangerGets stranger, Func<string, TenantOwner, HttpRequestMessage> request) =>
        new(operation, stranger, async (database, owner, caller) =>
        {
            var id = await SaveRecord(database, owner);
            return new TenantAttempt(id, request(id, caller));
        });

    private static HttpRequestMessage Get(string path) => new(HttpMethod.Get, $"/tenant-probe/{path}");

    private static HttpRequestMessage Post(string path, object? body = null) =>
        new(HttpMethod.Post, $"/tenant-probe/{path}") { Content = body is null ? null : JsonContent.Create(body) };

    private static async Task<string> SaveRecord(IMongoDatabase database, TenantOwner owner)
    {
        var id = EntityId.New();
        await database.GetCollection<ProbeRecord>(ProbeRecord.Collection).InsertOneAsync(
            new ProbeRecord
            {
                Id = ObjectId.Parse(id),
                ClinicId = ObjectId.Parse(owner.ClinicId),
                DoctorId = ObjectId.Parse(owner.DoctorId),
                PatientId = ObjectId.Parse(owner.PatientId),
                UserId = ObjectId.Parse(owner.UserId),
            },
            cancellationToken: TestContext.Current.CancellationToken);
        return id;
    }
}
