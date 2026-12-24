using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Web;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Auth;

/// <summary>QA-AUTH-03, through HTTP and with the real database.</summary>
public sealed class SessionTests : IAsyncLifetime
{
    private const string Email = "staff@example.com";
    private const string Password = "correct horse battery";
    private const string CookieName = "cm_refresh";
    private const string ClinicId = "65f0c0ffee65f0c0ffee65c1";

    private readonly ShiftedTime _time = new();
    private readonly string _phone = NewPhone();
    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;

    public SessionTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        settings["RateLimits:otp:Requests"] = "1000";
        settings["RateLimits:login:Requests"] = "1000";
        _factory = new ApiFactory(settings);
        _api = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services
            .AddSingleton<TimeProvider>(_time)
            .AddSingleton<ILeakedPasswords, NoLeakedPassword>()));
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        _database = _mongo.GetDatabase(settings["Mongo:Database"]);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        // The tests send the cookie themselves, because a thief does not use the browser of the victim.
        _client = _api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
        await _factory.DisposeAsync();
        await _mongo.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
        _mongo.Dispose();
    }

    [Fact]
    public async Task Login_SetsACookieThatNoScriptAndNoOtherSiteCanUse()
    {
        await CreateStaff();

        foreach (var response in new[] { await PatientLoginResponse(), await StaffLoginResponse() })
        {
            using (response)
            {
                var cookie = CookieOf(response);
                Assert.True(cookie.HttpOnly);
                Assert.True(cookie.Secure);
                Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Strict, cookie.SameSite);
                Assert.Equal("/api/v1/auth", cookie.Path.Value);
                Assert.False(cookie.Domain.HasValue);
                Assert.InRange(cookie.Expires!.Value - _time.GetUtcNow(), TimeSpan.FromDays(6.99), TimeSpan.FromDays(7));
                Assert.DoesNotContain(cookie.Value.ToString(), await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task Refresh_GivesANewAccessTokenAndReplacesTheCookie()
    {
        var first = await LogInPatient();
        _time.Shift = TimeSpan.FromMinutes(20);

        using var response = await Refresh(first.Cookie);
        var second = await ReadSession(response);

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString().Split(',')[0]);
        Assert.Equal(first.UserId, second.UserId);
        Assert.Equal("PATIENT", second.Role);
        Assert.NotEqual(first.Cookie, second.Cookie);
        await ReadSession(await Refresh(second.Cookie));
        Assert.Equal(2, await Audits("SESSION_REFRESHED"));
    }

    [Fact]
    public async Task Refresh_WithACookieThatWasUsed_EndsTheWholeFamily()
    {
        var first = await LogInPatient();
        var other = await LogInPatient();
        var second = await ReadSession(await Refresh(first.Cookie));
        var third = await ReadSession(await Refresh(second.Cookie));

        await AssertRefused(first.Cookie);

        await AssertRefused(third.Cookie);
        await AssertRefused(second.Cookie);
        await ReadSession(await Refresh(other.Cookie));
        Assert.Equal(1, await Audits("SESSION_REUSE_DETECTED"));
    }

    [Fact]
    public async Task Refresh_WithOneCookieManyTimesAtOnce_WorksOnceAndEndsTheFamily()
    {
        var session = await LogInPatient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Refresh(session.Cookie)));

        var next = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var cookie = CookieOf(next).Value.ToString();
        Array.ForEach(responses, response => response.Dispose());
        await AssertRefused(cookie);
        Assert.Equal(1, await Audits("SESSION_REUSE_DETECTED"));
    }

    [Fact]
    public async Task Refresh_WhileAnOldCookieIsReused_NeverLeavesAWorkingSession()
    {
        for (var round = 0; round < 5; round++)
        {
            var first = await LogInPatient();
            var second = await ReadSession(await Refresh(first.Cookie));

            var refresh = Refresh(second.Cookie);
            var reuse = Refresh(first.Cookie);
            using var refreshed = await refresh;
            using var reused = await reuse;

            Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
            if (refreshed.StatusCode == HttpStatusCode.OK)
            {
                await AssertRefused(CookieOf(refreshed).Value.ToString());
            }

            _time.Shift += TimeSpan.FromMinutes(16);
        }
    }

    [Fact]
    public async Task Refresh_After7DaysWithoutUse_IsRefused()
    {
        var idle = await LogInPatient();
        var used = await LogInPatient();
        _time.Shift = TimeSpan.FromDays(6.9);
        used = await ReadSession(await Refresh(used.Cookie));

        _time.Shift = TimeSpan.FromDays(7);

        await AssertRefused(idle.Cookie);
        await ReadSession(await Refresh(used.Cookie));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nonsense")]
    public async Task Refresh_WithoutAKnownCookie_IsRefusedAndSavesNothing(string? cookie)
    {
        await AssertRefused(cookie);

        Assert.Empty(await All("refreshTokens"));
    }

    [Fact]
    public async Task Refresh_OfStaff_ReadsRoleAndClinicAgain()
    {
        await CreateStaff();
        var session = await LogInStaff();
        const string otherClinic = "65f0c0ffee65f0c0ffee65c2";
        await _database.GetCollection<BsonDocument>("staffUsers").UpdateOneAsync(
            FilterDefinition<BsonDocument>.Empty,
            Builders<BsonDocument>.Update.Set("clinicId", ObjectId.Parse(otherClinic)).Set("role", "CLINIC_ADMIN").Set("totpConfirmedAt", DateTime.UtcNow),
            cancellationToken: Cancel);

        var next = await ReadSession(await Refresh(session.Cookie));

        Assert.Equal(session.UserId, next.UserId);
        Assert.Equal("CLINIC_ADMIN", next.Role);
        Assert.Equal(otherClinic, new JsonWebToken(next.AccessToken).GetClaim("clinicId").Value);
    }

    [Fact]
    public async Task Refresh_OfARoleThatNowNeedsASecondFactor_IsRefusedWithoutOne()
    {
        await CreateStaff();
        var session = await LogInStaff();
        await _database.GetCollection<BsonDocument>("staffUsers").UpdateOneAsync(
            FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set("role", "CLINIC_ADMIN"), cancellationToken: Cancel);

        await AssertRefused(session.Cookie);
    }

    [Fact]
    public async Task SecondFactor_WhenTurnedOn_EndsOlderSessions()
    {
        await CreateStaff();
        var session = await LogInStaff();
        using var started = await Post("staff/totp", new { email = Email, password = Password });
        var uri = new Uri((await started.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("otpauthUri").GetString()!);
        var secret = HttpUtility.ParseQueryString(uri.Query)["secret"]!;
        await ReadSession(await Refresh((await LogInStaff()).Cookie));

        using var confirmed = await Post(
            "staff/totp", new { email = Email, password = Password, code = Totp.Code(secret, _time.GetUtcNow().UtcDateTime) });

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        await AssertAllRevoked();
        await AssertRefused(session.Cookie);
    }

    [Fact]
    public async Task Logout_WithTheCookieOfAnotherPerson_EndsThatSession()
    {
        await CreateStaff();
        var staff = await LogInStaff();
        var patient = await LogInPatient();

        using var response = await Logout(patient with { Cookie = staff.Cookie });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertRefused(staff.Cookie);
        await ReadSession(await Refresh(patient.Cookie));
    }

    [Fact]
    public async Task Logout_EndsThisSessionOnlyAndDeletesTheCookie()
    {
        var here = await LogInPatient();
        var elsewhere = await LogInPatient();
        here = await ReadSession(await Refresh(here.Cookie));

        using var response = await Logout(here);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var deleted = CookieOf(response);
        Assert.Equal(0, deleted.Value.Length);
        Assert.Equal("/api/v1/auth", deleted.Path.Value);
        Assert.True(deleted.Expires < _time.GetUtcNow());
        await AssertRefused(here.Cookie);
        await ReadSession(await Refresh(elsewhere.Cookie));
        Assert.Equal(1, await Audits("SESSION_ENDED"));
    }

    [Fact]
    public async Task Logout_Everywhere_EndsAllSessionsOfThisPersonAndOfNobodyElse()
    {
        await CreateStaff();
        var staff = await LogInStaff();
        var here = await LogInPatient();
        var elsewhere = await LogInPatient();

        using var response = await Logout(here, "?everywhere=true");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertRefused(here.Cookie);
        await AssertRefused(elsewhere.Cookie);
        await ReadSession(await Refresh(staff.Cookie));
        await ReadSession(await Refresh((await LogInPatient()).Cookie));
    }

    [Fact]
    public async Task Logout_EverywhereWithoutACookie_StillEndsAllSessions()
    {
        await CreateStaff();
        var session = await LogInStaff();

        using var response = await Logout(session with { Cookie = null }, "?everywhere=true");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertRefused(session.Cookie);
    }

    [Fact]
    public async Task Logout_Twice_AnswersTheSame()
    {
        var session = await LogInPatient();

        using var first = await Logout(session);
        using var second = await Logout(session);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task Logout_WithoutAnAccessToken_IsRefusedAndTheSessionGoesOn()
    {
        var session = await LogInPatient();

        using (var response = await Logout(session with { AccessToken = null }))
        {
            await ApiErrorTests.ReadError(response, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }

        await ReadSession(await Refresh(session.Cookie));
    }

    [Fact]
    public async Task Logout_WithAValueThatIsNotTrueOrFalse_Is422()
    {
        var session = await LogInPatient();

        using var response = await Logout(session, "?everywhere=maybe");

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task SuspendedStaff_CannotRefreshOrLogInUntilRestored()
    {
        var id = await CreateStaff();
        var session = await LogInStaff();

        await ChangeStaff(id, (suspension, transaction, user) => suspension.SuspendAsync(transaction, user, Cancel));

        // Before any refresh, because a refused refresh ends the session too.
        await AssertAllRevoked();
        await AssertRefused(session.Cookie);
        using (var login = await StaffLoginResponse())
        {
            await ApiErrorTests.ReadError(login, HttpStatusCode.Unauthorized, "LOGIN_FAILED");
        }

        await ChangeStaff(id, (suspension, transaction, user) => suspension.RestoreAsync(transaction, user, Cancel));
        await AssertRefused(session.Cookie);
        await ReadSession(await Refresh((await LogInStaff()).Cookie));
    }

    [Fact]
    public async Task Suspension_WhileARefreshRuns_LeavesNoSessionForAfterTheRestore()
    {
        var id = await CreateStaff();
        for (var round = 0; round < 5; round++)
        {
            var session = await LogInStaff();

            var refresh = Refresh(session.Cookie);
            await ChangeStaff(id, (suspension, transaction, user) => suspension.SuspendAsync(transaction, user, Cancel));
            using var refreshed = await refresh;

            await AssertAllRevoked();
            await ChangeStaff(id, (suspension, transaction, user) => suspension.RestoreAsync(transaction, user, Cancel));
        }
    }

    [Fact]
    public async Task Closing_WhileTheSamePersonLogsIn_LeavesNoWorkingSession()
    {
        for (var round = 0; round < 5; round++)
        {
            // A phone of its own, because one phone gets only three codes.
            var phone = NewPhone();
            var here = await ReadSession(await PatientLoginResponse(phone));
            var code = await RequestCode(phone);

            var login = Post("otp/verify", code);
            using var closed = await CloseAccount(here);
            using var loggedIn = await login;

            // The login came first and its session has ended, or it came later and made a new account.
            Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
            var closedPatients = (await All("patients")).Where(patient => patient["status"] == "CLOSED").Select(patient => patient["_id"]).ToHashSet();
            Assert.All(
                (await All("refreshTokens")).Where(token => closedPatients.Contains(token["userId"])),
                token => Assert.True(token["revokedAt"].IsValidDateTime));
        }
    }

    [Fact]
    public async Task Refresh_WhenOnlyTheStatusChanged_IsRefusedToo()
    {
        await CreateStaff();
        var staff = await LogInStaff();
        var patient = await LogInPatient();
        await SetStatus("staffUsers", "SUSPENDED");
        await SetStatus("patients", "ERASED");

        await AssertRefused(staff.Cookie);
        await AssertRefused(patient.Cookie);

        await SetStatus("staffUsers", "ACTIVE");
        await AssertRefused(staff.Cookie);
    }

    [Fact]
    public async Task ClosedPatient_LosesAllSessionsAtTheWithdrawal()
    {
        var here = await LogInPatient();
        var elsewhere = await LogInPatient();

        using var withdrawn = await CloseAccount(here);

        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        await AssertAllRevoked();
        await AssertRefused(here.Cookie);
        await AssertRefused(elsewhere.Cookie);
        Assert.Equal(1, await Audits("ALL_SESSIONS_ENDED"));
    }

    [Fact]
    public async Task NewPassword_EndsAllSessions()
    {
        await CreateStaff();
        var one = await LogInStaff();
        var two = await LogInStaff();
        using (var asked = await Post("password-reset", new { email = Email }))
        {
            Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
        }

        await AcceptOpenLink("a completely new one");

        await AssertRefused(one.Cookie);
        await AssertRefused(two.Cookie);
        await ReadSession(await Refresh((await LogInStaff("a completely new one")).Cookie));
    }

    [Fact]
    public async Task Database_HoldsNoTokenAndTheAuditLogNamesThePerson()
    {
        var session = await LogInPatient();
        var next = await ReadSession(await Refresh(session.Cookie));

        foreach (var collection in new[] { "refreshTokens", "auditLogs" })
        {
            Assert.All(await All(collection), record =>
            {
                Assert.DoesNotContain(session.Cookie!, record.ToString(), StringComparison.Ordinal);
                Assert.DoesNotContain(next.Cookie!, record.ToString(), StringComparison.Ordinal);
            });
        }

        var audit = Assert.Single(await All("auditLogs"), audit => audit["action"] == "SESSION_REFRESHED");
        Assert.Equal("patient", audit["entityType"].AsString);
        Assert.Equal(session.UserId, audit["entityId"].ToString());
    }

    [Fact]
    public async Task Indexes_KeepTokensUniqueAndDeleteOldOnes()
    {
        using var cursor = await _database.GetCollection<BsonDocument>("refreshTokens").Indexes.ListAsync(Cancel);
        var indexes = await cursor.ToListAsync(Cancel);

        Assert.True(Assert.Single(indexes, index => index["name"] == "tokenHash_1")["unique"].AsBoolean);
        Assert.Equal(0, Assert.Single(indexes, index => index["name"] == "expiresAt_1")["expireAfterSeconds"].ToInt32());
        Assert.Contains(indexes, index => index["name"] == "familyId_1");
        Assert.Contains(indexes, index => index["name"] == "userId_1");
    }

    private static string NewPhone() =>
        "+91" + (6_000_000_000 + RandomNumberGenerator.GetInt32(int.MaxValue)).ToString(CultureInfo.InvariantCulture);

    private static SetCookieHeaderValue CookieOf(HttpResponseMessage response) =>
        Assert.Single(SetCookieHeaderValue.ParseList([.. response.Headers.GetValues("Set-Cookie")]), cookie => cookie.Name == CookieName);

    private static async Task<Session> ReadSession(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
            var accessToken = body.GetProperty("accessToken").GetString()!;
            return new Session(
                accessToken, CookieOf(response).Value.ToString(), new JsonWebToken(accessToken).Subject, body.GetProperty("role").GetString()!);
        }
    }

    private Task<HttpResponseMessage> Post(string path, object body) =>
        _client.PostAsJsonAsync(new Uri($"/api/v1/auth/{path}", UriKind.Relative), body, Cancel);

    private async Task<HttpResponseMessage> Send(string path, string? cookie, string? accessToken = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/api/v1/auth/{path}", UriKind.Relative));
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"{CookieName}={cookie}");
        }

        request.Headers.Authorization = accessToken is null ? null : new AuthenticationHeaderValue("Bearer", accessToken);
        return await _client.SendAsync(request, Cancel);
    }

    private Task<HttpResponseMessage> Refresh(string? cookie) => Send("refresh", cookie);

    private Task<HttpResponseMessage> Logout(Session session, string query = "") => Send($"logout{query}", session.Cookie, session.AccessToken);

    private async Task AssertRefused(string? cookie)
    {
        using var response = await Refresh(cookie);
        await ApiErrorTests.ReadError(response, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    private async Task AssertAllRevoked() =>
        Assert.All(await All("refreshTokens"), token => Assert.True(token["revokedAt"].IsValidDateTime));

    private async Task<HttpResponseMessage> CloseAccount(Session session)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri("/api/v1/me/consents/account_booking", UriKind.Relative))
        {
            Content = JsonContent.Create(new { granted = false, noticeVersion = ConsentNotices.CurrentVersion }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return await _client.SendAsync(request, Cancel);
    }

    private async Task<HttpResponseMessage> PatientLoginResponse(string? phone = null) =>
        await Post("otp/verify", await RequestCode(phone ?? _phone));

    /// <summary>The body that logs in with a new code.</summary>
    private async Task<object> RequestCode(string phone)
    {
        using var asked = await Post("otp", new { phone });
        Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
        var challengeId = (await asked.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("challengeId").GetString();
        var code = (await All("fakeMessages")).Last(message => message["to"] == phone)["text"].AsString[..6];
        var profile = new { name = "Asha Rao", email = "asha@example.com", adultConfirmed = true, noticeVersion = ConsentNotices.CurrentVersion };
        return new { challengeId, code, profile };
    }

    private async Task<Session> LogInPatient() => await ReadSession(await PatientLoginResponse());

    private Task<HttpResponseMessage> StaffLoginResponse(string password = Password) => Post("staff/login", new { email = Email, password });

    private async Task<Session> LogInStaff(string password = Password) => await ReadSession(await StaffLoginResponse(password));

    private async Task<string> CreateStaff()
    {
        await using var services = _api.Services.CreateAsyncScope();
        var invitations = services.ServiceProvider.GetRequiredService<StaffInvitations>();
        var invited = await UnitOfWork(services).RunAsync(
            (transaction, cancel) => invitations.InviteAsync(transaction, Email, UserRole.FrontDesk, StaffScope.OfClinic(ClinicId), cancel),
            Cancel);
        await AcceptOpenLink(Password);
        return invited.Value;
    }

    private async Task AcceptOpenLink(string password)
    {
        var link = (await All("staffLinks")).Single(link => !link.TryGetValue("usedAt", out var used) || used.IsBsonNull);
        var address = _api.Services.GetRequiredService<StaffLinkToken>().AddressOf(link["_id"].ToString()!);
        using var response = await Post("invitations/accept", new { token = address.Split("#token=")[1], password });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task ChangeStaff(string id, Func<StaffSuspension, ITransaction, StaffUser, Task> change)
    {
        await using var services = _api.Services.CreateAsyncScope();
        var staff = services.ServiceProvider.GetRequiredService<IStaffUserRepository>();
        var suspension = services.ServiceProvider.GetRequiredService<StaffSuspension>();
        await UnitOfWork(services).RunAsync(
            async (transaction, cancel) =>
            {
                await change(suspension, transaction, (await staff.FindAsync(id, cancel))!);
                return Result.Success();
            },
            Cancel);
    }

    // The caller of the API is read from the request, and here is none.
    private static IUnitOfWork UnitOfWork(AsyncServiceScope services)
    {
        services.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext();
        return services.ServiceProvider.GetRequiredService<IUnitOfWork>();
    }

    private Task SetStatus(string collection, string status) =>
        _database.GetCollection<BsonDocument>(collection).UpdateManyAsync(
            FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set("status", status), cancellationToken: Cancel);

    private async Task<int> Audits(string action) => (await All("auditLogs")).Count(audit => audit["action"] == action);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).SortBy(record => record["createdAt"]).ToListAsync(Cancel);

    private sealed record Session(string? AccessToken, string? Cookie, string UserId, string Role);

    private sealed class NoLeakedPassword : ILeakedPasswords
    {
        public Task<bool> ContainsAsync(string password, CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
