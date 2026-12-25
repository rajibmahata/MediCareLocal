using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using MediCareLocal.IntegrationTests.Auth;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Admin;

/// <summary>The real API and worker on a database of their own, for the tests of the admin endpoints.</summary>
internal sealed class AdminTestApi : IAsyncDisposable
{
    public const string Password = "correct horse battery";

    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;
    private readonly MongoClient _mongo;
    private readonly HttpClient _client;

    public AdminTestApi(SharedDependencies shared)
    {
        var name = TestWorker.NewName();
        Worker = new TestWorker(shared, name);
        var settings = shared.Settings;
        settings["Mongo:Database"] = name;
        settings["RateLimits:login:Requests"] = "1000";
        _factory = new ApiFactory(settings);
        _api = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services
            .AddSingleton<TimeProvider>(Time)
            .AddSingleton<ILeakedPasswords, NoLeakedPasswords>()));
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        Database = _mongo.GetDatabase(name);
        _client = _api.CreateClient();
    }

    public TestWorker Worker { get; }

    public ShiftedTime Time { get; } = new();

    public IMongoDatabase Database { get; }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
        await _factory.DisposeAsync();
        await Worker.DisposeAsync();
        _mongo.Dispose();
    }

    public string Token(UserRole role, StaffScope scope, string userId = "65f0c0ffee65f0c0ffee65a1") =>
        _api.Services.GetRequiredService<IAccessTokens>().Issue(userId, role, scope).Token;

    public string AdminToken(params string[] permissions) => Token(UserRole.Admin, StaffScope.OfAdmin(permissions));

    /// <summary>Everyone who may not use an endpoint for this permission. Without one, only the root admin may.</summary>
    public string?[] OthersThan(string? permission) =>
    [
        null,
        Token(UserRole.Patient, StaffScope.Platform),
        Token(UserRole.Doctor, StaffScope.OfDoctor("65f0c0ffee65f0c0ffee65d1")),
        Token(UserRole.FrontDesk, StaffScope.OfClinic("65f0c0ffee65f0c0ffee65c1")),
        Token(UserRole.ClinicAdmin, StaffScope.OfClinic("65f0c0ffee65f0c0ffee65c1")),
        AdminToken([.. AdminPermissions.All.Where(other => other != permission)]),
    ];

    public async Task AssertRefusesOthersThan(string? permission, HttpMethod method, string path, object? body = null)
    {
        foreach (var token in OthersThan(permission))
        {
            using var response = await Send(method, path, token, body);
            await (token is null
                ? ApiErrorTests.ReadError(response, HttpStatusCode.Unauthorized, "UNAUTHENTICATED")
                : ApiErrorTests.ReadError(response, HttpStatusCode.Forbidden, "FORBIDDEN"));
        }
    }

    public async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1{path}");
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        request.Content = body switch
        {
            null => null,
            string json => new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            _ => JsonContent.Create(body),
        };
        return await _client.SendAsync(request, Cancel);
    }

    public async Task<JsonElement> Read(HttpMethod method, string path, string? token, object? body = null, HttpStatusCode status = HttpStatusCode.OK)
    {
        using var response = await Send(method, path, token, body);
        Assert.Equal(status, response.StatusCode);
        return status == HttpStatusCode.NoContent ? default : await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    public async Task AssertError(HttpMethod method, string path, string? token, object? body, HttpStatusCode status, string code)
    {
        using var response = await Send(method, path, token, body);
        await ApiErrorTests.ReadError(response, status, code);
    }

    /// <summary>A person who has set a password and, when the role needs it, the second factor.</summary>
    /// <returns>The id, and the secret of the authenticator app.</returns>
    public async Task<(string Id, string? Secret)> CreateStaff(string email, UserRole role, StaffScope scope, bool withTotp = true)
    {
        var id = await Invite(email, role, scope);
        var link = Assert.Single(await All("staffLinks"), link => link["staffUserId"].ToString() == id && !HasEnded(link));
        await AcceptLink(link["_id"].ToString()!);
        return (id, withTotp ? await EnrolTotp(email) : null);
    }

    public async Task<string> Invite(string email, UserRole role, StaffScope scope)
    {
        await using var services = Worker.NewScope();
        var invitations = services.ServiceProvider.GetRequiredService<StaffInvitations>();
        var invited = await services.ServiceProvider.GetRequiredService<Application.Transactions.IUnitOfWork>().RunAsync(
            (transaction, cancel) => invitations.InviteAsync(transaction, email, role, scope, cancel), Cancel);
        return invited.Value;
    }

    public async Task AcceptLink(string linkId, string password = Password)
    {
        var token = Worker.Services.GetRequiredService<StaffLinkToken>().AddressOf(linkId).Split("#token=")[1];
        await Read(HttpMethod.Post, "/auth/invitations/accept", token: null, new { token, password }, HttpStatusCode.NoContent);
    }

    public async Task<string> EnrolTotp(string email, string password = Password)
    {
        var started = await Read(HttpMethod.Post, "/auth/staff/totp", token: null, new { email, password });
        var secret = started.GetProperty("otpauthUri").GetString()!.Split("secret=")[1].Split('&')[0];
        await Read(HttpMethod.Post, "/auth/staff/totp", token: null, new { email, password, code = Code(secret) });
        return secret;
    }

    public Task<HttpResponseMessage> Login(string email, string? secret, string password = Password) =>
        Send(HttpMethod.Post, "/auth/staff/login", token: null, new { email, password, totpCode = secret is null ? null : Code(secret) });

    public static bool HasEnded(BsonDocument link) => link.TryGetValue("usedAt", out var used) && !used.IsBsonNull;

    public async Task<BsonDocument> Staff(string id) => Assert.Single(await All("staffUsers"), user => user["_id"].ToString() == id);

    public async Task<List<BsonDocument>> Audits(string action) =>
        [.. (await All("auditLogs")).Where(audit => audit["action"] == action)];

    public Task<List<BsonDocument>> All(string collection) =>
        Database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).SortBy(record => record["_id"]).ToListAsync(Cancel);

    private string Code(string secret) => Totp.Code(secret, Time.GetUtcNow().UtcDateTime);

    private sealed class NoLeakedPasswords : ILeakedPasswords
    {
        public Task<bool> ContainsAsync(string password, CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
