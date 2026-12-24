using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Auth;

/// <summary>QA-AUTH-02, through HTTP, with the real database and the real worker.</summary>
public sealed class StaffLoginTests : IAsyncLifetime
{
    private const string Email = "staff@example.com";
    private const string Password = "correct horse battery";
    private const string Leaked = "a password that leaked";
    private const string ClinicId = "65f0c0ffee65f0c0ffee65c1";
    private const string DoctorId = "65f0c0ffee65f0c0ffee65d1";

    private static readonly StaffScope Clinic = StaffScope.OfClinic(ClinicId);

    private readonly ShiftedTime _time = new();
    private readonly TestWorker _worker;
    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;

    public StaffLoginTests(SharedDependencies shared)
    {
        var name = TestWorker.NewName();
        _worker = new TestWorker(shared, name);
        var settings = shared.Settings;
        settings["Mongo:Database"] = name;
        settings["RateLimits:login:Requests"] = "1000";
        _factory = new ApiFactory(settings);
        _api = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services
            .AddSingleton<TimeProvider>(_time)
            .AddSingleton<ILeakedPasswords, OneLeakedPassword>()));
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        _database = _mongo.GetDatabase(name);
    }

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
        await _factory.DisposeAsync();
        await _worker.DisposeAsync();
        _mongo.Dispose();
    }

    [Theory]
    [InlineData(UserRole.ClinicAdmin)]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.RootAdmin)]
    public async Task Login_OfARoleThatNeedsASecondFactor_GivesNoTokenWithoutIt(UserRole role)
    {
        await CreateStaff(role, role == UserRole.ClinicAdmin ? Clinic : StaffScope.Platform);

        await AssertRefused(await Login(), "TOTP_SETUP_REQUIRED");
        await AssertRefused(await Login(code: "123456"), "TOTP_SETUP_REQUIRED");
        var secret = await EnrolTotp();

        await AssertRefused(await Login(), "TOTP_REQUIRED");
        await AssertRefused(await Login(code: WrongCode(secret)), "LOGIN_FAILED");
        var session = await ReadSession(await Login(code: Code(secret)));
        Assert.Equal(JsonNamingPolicy.SnakeCaseUpper.ConvertName(role.ToString()), session.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_OfFrontDesk_NeedsNoSecondFactorAndTheTokenHoldsTheClinic()
    {
        var id = await CreateStaff(UserRole.FrontDesk, Clinic);

        using var response = await Login(email: "Staff@Example.com");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString().Split(',')[0]);
        var token = Token(await ReadSession(response));
        Assert.Equal(id, token.Subject);
        Assert.Equal(ClinicId, token.GetClaim("clinicId").Value);
        Assert.False(token.TryGetClaim("doctorId", out _));
        Assert.DoesNotContain(token.Claims, claim => claim.Value.Contains('@', StringComparison.Ordinal));
    }

    [Fact]
    public async Task Login_OfADoctor_HasAnOptionalSecondFactorThatCountsOnceItIsSetUp()
    {
        await CreateStaff(UserRole.Doctor, StaffScope.OfDoctor(DoctorId));
        Assert.Equal(DoctorId, Token(await ReadSession(await Login())).GetClaim("doctorId").Value);

        var secret = await EnrolTotp();

        await AssertRefused(await Login(), "TOTP_REQUIRED");
        await ReadSession(await Login(code: Code(secret)));
    }

    [Fact]
    public async Task Login_OfAnAdmin_PutsThePermissionsInTheToken()
    {
        await CreateStaff(UserRole.Admin, StaffScope.OfAdmin(["admin.audit", "admin.support"]));
        var secret = await EnrolTotp();

        var token = Token(await ReadSession(await Login(code: Code(secret))));

        Assert.Equal(["admin.audit", "admin.support"], token.Claims.Where(claim => claim.Type == "permission").Select(claim => claim.Value));
    }

    [Fact]
    public async Task Login_AfterFiveWrongPasswords_IsLockedFor15Minutes()
    {
        await CreateStaff(UserRole.FrontDesk, Clinic);
        for (var i = 0; i < 5; i++)
        {
            await AssertRefused(await Login("wrong password"), "LOGIN_FAILED");
        }

        await AssertRefused(await Login(), "LOGIN_FAILED");
        _time.Shift = TimeSpan.FromMinutes(14.5);
        await AssertRefused(await Login(), "LOGIN_FAILED");
        Assert.Equal(5, await Audits("STAFF_LOGIN_REFUSED"));

        _time.Shift = TimeSpan.FromMinutes(15.1);
        await ReadSession(await Login());
    }

    [Fact]
    public async Task Login_AfterFourWrongPasswords_WorksAndStartsCountingAgain()
    {
        await CreateStaff(UserRole.FrontDesk, Clinic);
        for (var round = 0; round < 2; round++)
        {
            for (var i = 0; i < 4; i++)
            {
                await AssertRefused(await Login("wrong password"), "LOGIN_FAILED");
            }

            await ReadSession(await Login());
        }
    }

    [Fact]
    public async Task Login_WithFiveWrongCodes_LocksTooAndTheRightPasswordDoesNotResetTheCount()
    {
        await CreateStaff(UserRole.ClinicAdmin, Clinic);
        var secret = await EnrolTotp();
        for (var i = 0; i < 5; i++)
        {
            await AssertRefused(await Login(), "TOTP_REQUIRED");
            await AssertRefused(await Login(code: WrongCode(secret)), "LOGIN_FAILED");
        }

        await AssertRefused(await Login(), "LOGIN_FAILED");
        await AssertRefused(await Login(code: Code(secret)), "LOGIN_FAILED");
    }

    [Fact]
    public async Task Login_WithManyWrongPasswordsAtOnce_CountsNoMoreThanFive()
    {
        await CreateStaff(UserRole.FrontDesk, Clinic);

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Login("wrong password")));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        Array.ForEach(responses, response => response.Dispose());
        Assert.Equal(5, await Audits("STAFF_LOGIN_REFUSED"));
        await AssertRefused(await Login(), "LOGIN_FAILED");
    }

    [Fact]
    public async Task Code_WorksOnceAlsoWhenItIsUsedTwiceAtTheSameTime()
    {
        await CreateStaff(UserRole.ClinicAdmin, Clinic);
        var code = Code(await EnrolTotp());

        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Login(code: code)));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Array.ForEach(responses, response => response.Dispose());
    }

    [Fact]
    public async Task Login_WithAnUnknownEmailOrBeforeTheInvitationIsAccepted_GetsTheAnswerOfAWrongPassword()
    {
        await Invite(UserRole.FrontDesk, Clinic);

        await AssertRefused(await Login(), "LOGIN_FAILED");
        await AssertRefused(await Login(email: "nobody@example.com"), "LOGIN_FAILED");
    }

    [Fact]
    public async Task SecondFactor_NeedsTheRightPasswordAndCannotBeReplaced()
    {
        await CreateStaff(UserRole.ClinicAdmin, Clinic);
        await AssertRefused(await Totp(password: "wrong password"), "LOGIN_FAILED");
        using (var tooEarly = await Totp(code: "123456"))
        {
            await ApiErrorTests.ReadError(tooEarly, HttpStatusCode.BadRequest, "OTP_INVALID");
        }

        var secret = await EnrolTotp();

        using var again = await Totp();
        await ApiErrorTests.ReadError(again, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ReadSession(await Login(code: Code(secret)));
        var stored = Assert.Single(await All("staffUsers"));
        Assert.DoesNotContain(secret, stored.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Password, stored.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecondFactor_CountsOnlyAfterARightCode()
    {
        await CreateStaff(UserRole.ClinicAdmin, Clinic);
        using var started = await Totp();
        var secret = await ReadSecret(started);

        using var wrong = await Totp(code: WrongCode(secret));

        await ApiErrorTests.ReadError(wrong, HttpStatusCode.BadRequest, "OTP_INVALID");
        await AssertRefused(await Login(code: Code(secret)), "TOTP_SETUP_REQUIRED");
    }

    [Fact]
    public async Task Invitation_ArrivesByEmailAndItsLinkWorksOnce()
    {
        await _worker.StartAsync();
        await Invite(UserRole.FrontDesk, Clinic);
        var token = await TokenFromEmail("staff_invited");

        using var accepted = await Accept(token);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        await ReadSession(await Login());

        await AssertLinkInvalid(token, "another good password");
        await ReadSession(await Login());
        var outbox = Assert.Single(await All("outbox"));
        Assert.Equal(["staffLinkId"], outbox["payload"].AsBsonDocument.Names);
        var secretPart = token.Split('.')[1];
        foreach (var collection in new[] { "staffLinks", "outbox", "notifications", "auditLogs" })
        {
            Assert.All(await All(collection), record => Assert.DoesNotContain(secretPart, record.ToString(), StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Invitation_EndsAfter72Hours()
    {
        var token = await InviteForToken(UserRole.FrontDesk, Clinic);

        _time.Shift = TimeSpan.FromHours(72) + TimeSpan.FromSeconds(1);
        await AssertLinkInvalid(token);

        _time.Shift = TimeSpan.FromHours(71.9);
        using var response = await Accept(token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Invitation_UsedTwiceAtOnce_SetsOnePassword()
    {
        var token = await InviteForToken(UserRole.FrontDesk, Clinic);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Accept(token, $"password number {i}")));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.NoContent));
        Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.BadRequest));
        Array.ForEach(responses, response => response.Dispose());
    }

    [Fact]
    public async Task Invitation_SentAgain_EndsTheOldLink()
    {
        var first = await InviteForToken(UserRole.FrontDesk, Clinic);
        var second = await InviteForToken(UserRole.FrontDesk, Clinic);

        await AssertLinkInvalid(first);
        using var response = await Accept(second);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Single(await All("staffUsers"));
    }

    [Fact]
    public async Task Invitation_ForAnEmailOfAnotherAccount_IsRefused()
    {
        await Invite(UserRole.FrontDesk, Clinic);

        var otherClinic = await TryInvite(UserRole.FrontDesk, StaffScope.OfClinic("65f0c0ffee65f0c0ffee65c2"));
        var otherRole = await TryInvite(UserRole.ClinicAdmin, Clinic);

        Assert.Equal(ErrorCode.InUse, otherClinic.Error?.Code);
        Assert.Equal(ErrorCode.InUse, otherRole.Error?.Code);
        Assert.Single(await All("staffLinks"));
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("65f0c0ffee65f0c0ffee65f0.")]
    [InlineData("65f0c0ffee65f0c0ffee65f0.0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("a.b.c")]
    public Task Link_ThatThisServerDidNotMake_IsRefused(string token) => AssertLinkInvalid(token);

    [Theory]
    [InlineData("eleven char", "VALIDATION_FAILED")]
    [InlineData(Leaked, "PASSWORD_LEAKED")]
    public async Task Password_ThatIsShortOrLeaked_IsRefusedAndTheLinkStillWorks(string password, string code)
    {
        var token = await InviteForToken(UserRole.FrontDesk, Clinic);

        using var refused = await Accept(token, password);

        var error = await ApiErrorTests.ReadError(refused, HttpStatusCode.UnprocessableEntity, code);
        Assert.True(error.GetProperty("fields").TryGetProperty("password", out _));
        using var accepted = await Accept(token);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
    }

    [Fact]
    public async Task PasswordReset_AnswersAndStoresTheSameForKnownAndUnknownEmails()
    {
        await CreateStaff(UserRole.FrontDesk, Clinic);
        var linksBefore = (await All("staffLinks")).Count;
        var outboxBefore = (await All("outbox")).Count;

        using var known = await Reset(Email);
        using var unknown = await Reset("nobody@example.com");

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(Cancel), await unknown.Content.ReadAsStringAsync(Cancel));
        Assert.Equal(known.Headers.Select(header => header.Key), unknown.Headers.Select(header => header.Key));
        Assert.Equal(linksBefore + 2, (await All("staffLinks")).Count);
        Assert.Equal(outboxBefore + 2, (await All("outbox")).Count);
        Assert.Equal(2, await Audits("PASSWORD_RESET_REQUESTED"));
    }

    [Fact]
    public async Task PasswordReset_EmailsOnlyKnownPeopleAndItsLinkSetsANewPasswordAndEndsALock()
    {
        await CreateStaff(UserRole.FrontDesk, Clinic);
        for (var i = 0; i < 5; i++)
        {
            await AssertRefused(await Login("wrong password"), "LOGIN_FAILED");
        }

        using (await Reset("nobody@example.com"))
        using (await Reset(Email))
        {
        }

        await _worker.StartAsync();
        var token = await TokenFromEmail("password_reset");
        await Eventually.IsTrue(() => _worker.OutboxIsAll("SENT"));
        using var accepted = await Accept(token, "a completely new one");

        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        await AssertRefused(await Login(), "LOGIN_FAILED");
        await ReadSession(await Login("a completely new one"));
        Assert.DoesNotContain(await All("fakeMessages"), message => message["to"] == "nobody@example.com");
        await AssertLinkInvalid(token);
    }

    [Fact]
    public async Task PasswordReset_LinkEndsAfterOneHour()
    {
        await CreateStaff(UserRole.FrontDesk, Clinic);
        using (await Reset(Email))
        {
        }

        var link = (await All("staffLinks")).Last(link => link["purpose"] == "PASSWORD_RESET");
        _time.Shift = TimeSpan.FromMinutes(61);

        await AssertLinkInvalid(TokenOf(link["_id"].ToString()!));
    }

    [Fact]
    public async Task PasswordReset_KeepsTheSecondFactor()
    {
        await CreateStaff(UserRole.ClinicAdmin, Clinic);
        var secret = await EnrolTotp();
        using (await Reset(Email))
        {
        }

        var link = (await All("staffLinks")).Last(link => link["purpose"] == "PASSWORD_RESET");
        using var accepted = await Accept(TokenOf(link["_id"].ToString()!), "a completely new one");

        await AssertRefused(await Login("a completely new one"), "TOTP_REQUIRED");
        await ReadSession(await Login("a completely new one", Code(secret)));
    }

    [Theory]
    [InlineData(Email)]
    [InlineData("nobody@example.com")]
    public async Task PasswordReset_FourthTimeIn15Minutes_Is429ForEveryEmail(string email)
    {
        await CreateStaff(UserRole.FrontDesk, Clinic);
        for (var i = 0; i < 3; i++)
        {
            using var accepted = await Reset(email);
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        }

        using var refused = await Reset(email);

        await ApiErrorTests.ReadError(refused, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.NotNull(refused.Headers.RetryAfter);
    }

    [Fact]
    public async Task Input_ThatIsNotValid_Is422AndNamesTheField()
    {
        using var login = await Post("staff/login", new { email = "staff", password = "" });
        using var code = await Post("staff/login", new { email = Email, password = Password, totpCode = "12a456" });
        using var reset = await Reset("staff@example");

        Assert.Equal(["email", "password"], await Fields(login));
        Assert.Equal(["totpCode"], await Fields(code));
        Assert.Equal(["email"], await Fields(reset));

        static async Task<string[]> Fields(HttpResponseMessage response) =>
            [.. (await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED"))
                .GetProperty("fields").EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal)];
    }

    [Fact]
    public async Task RootAdmin_IsCreatedOnceAndCanLogIn()
    {
        var typo = await CreateRoot("rot@example.com");
        var link = await CreateRoot(Email);
        Assert.True(link.IsSuccess);
        await AssertLinkInvalid(TokenIn(typo.Value.Address));

        using var accepted = await Accept(TokenIn(link.Value.Address));
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        var secret = await EnrolTotp();
        Assert.Equal("ROOT_ADMIN", (await ReadSession(await Login(code: Code(secret)))).GetProperty("role").GetString());

        Assert.Equal(ErrorCode.InvalidStateChange, (await CreateRoot("second@example.com")).Error?.Code);
        Assert.Equal(Email, Assert.Single(await All("staffUsers"))["email"].AsString);
        Assert.Empty(await All("outbox"));
    }

    [Fact]
    public async Task Production_WithTheFakeSender_NeverStoresTheLink()
    {
        await using var production = _api.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        var sender = production.Services.GetServices<INotificationSender>().Single(sender => sender.Channel == NotificationChannel.Email);

        var result = await sender.SendAsync(
            new OutgoingMessage { To = Email, Template = "staff_invited", Locale = "en", Text = "link", HoldsSecret = true }, Cancel);

        Assert.Equal(SendStatus.Rejected, result.Status);
        Assert.Empty(await All("fakeMessages"));
    }

    [Fact]
    public async Task Indexes_KeepEmailsUniqueAndDeleteOldLinks()
    {
        Assert.True(Assert.Single(await Indexes("staffUsers"), index => index["name"] == "email_1")["unique"].AsBoolean);
        Assert.Equal(0, Assert.Single(await Indexes("staffLinks"), index => index["name"] == "expiresAt_1")["expireAfterSeconds"].ToInt32());
    }

    private static string TokenIn(string address)
    {
        var url = new Uri(address);
        Assert.Equal("https://app.example.com/set-password", url.GetLeftPart(UriPartial.Path));
        Assert.StartsWith("#token=", url.Fragment, StringComparison.Ordinal);
        return url.Fragment["#token=".Length..];
    }

    private static JsonWebToken Token(JsonElement session) => new(session.GetProperty("accessToken").GetString());

    private static async Task<JsonElement> ReadSession(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        }
    }

    private static async Task AssertRefused(HttpResponseMessage response, string code)
    {
        using (response)
        {
            await ApiErrorTests.ReadError(response, HttpStatusCode.Unauthorized, code);
        }
    }

    private static async Task<string> ReadSecret(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var uri = new Uri((await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("otpauthUri").GetString()!);
        Assert.Equal("otpauth://totp/", uri.GetLeftPart(UriPartial.Authority) + "/");
        return HttpUtility.ParseQueryString(uri.Query)["secret"]!;
    }

    private Task<HttpResponseMessage> Post(string path, object body) =>
        _client.PostAsJsonAsync(new Uri($"/api/v1/auth/{path}", UriKind.Relative), body, Cancel);

    private Task<HttpResponseMessage> Login(string password = Password, string? code = null, string email = Email) =>
        Post("staff/login", new { email, password, totpCode = code });

    private Task<HttpResponseMessage> Totp(string password = Password, string? code = null) =>
        Post("staff/totp", new { email = Email, password, code });

    private Task<HttpResponseMessage> Accept(string token, string password = Password) =>
        Post("invitations/accept", new { token, password });

    private Task<HttpResponseMessage> Reset(string email) => Post("password-reset", new { email });

    private async Task AssertLinkInvalid(string token, string password = Password)
    {
        using var response = await Accept(token, password);
        await ApiErrorTests.ReadError(response, HttpStatusCode.BadRequest, "LINK_INVALID");
    }

    private string Code(string secret) => Application.Auth.Totp.Code(secret, _time.GetUtcNow().UtcDateTime);

    private string WrongCode(string secret)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var near = Enumerable.Range(-2, 5).Select(step => Application.Auth.Totp.Code(secret, now.AddSeconds(30 * step)));
        return Enumerable.Range(0, 10).Select(i => $"00000{i}").Except(near).First();
    }

    private async Task<string> EnrolTotp()
    {
        using var started = await Totp();
        var secret = await ReadSecret(started);
        using var confirmed = await Totp(code: Code(secret));
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.True((await confirmed.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("confirmed").GetBoolean());
        return secret;
    }

    private async Task<string> CreateStaff(UserRole role, StaffScope scope)
    {
        var token = await InviteForToken(role, scope);
        using var response = await Accept(token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return Assert.Single(await All("staffUsers"))["_id"].ToString()!;
    }

    private async Task Invite(UserRole role, StaffScope scope) => Assert.True((await TryInvite(role, scope)).IsSuccess);

    private async Task<string> InviteForToken(UserRole role, StaffScope scope)
    {
        await Invite(role, scope);
        return TokenOf((await All("staffLinks"))
            .Single(link => !link.TryGetValue("usedAt", out var used) || used.IsBsonNull)["_id"].ToString()!);
    }

    private string TokenOf(string linkId) => TokenIn(_worker.Services.GetRequiredService<StaffLinkToken>().AddressOf(linkId));

    private async Task<string> TokenFromEmail(string template)
    {
        var text = "";
        await Eventually.IsTrue(async () =>
        {
            var message = (await All("fakeMessages")).SingleOrDefault(message => message["template"] == template);
            Assert.True(message is null || message["to"] == Email);
            text = message?["text"].AsString ?? "";
            return message is not null;
        });
        return TokenIn(text.Split('\n').Single(line => line.StartsWith("https://", StringComparison.Ordinal)));
    }

    private async Task<Result<string>> TryInvite(UserRole role, StaffScope scope)
    {
        await using var services = _worker.Services.CreateAsyncScope();
        var invitations = services.ServiceProvider.GetRequiredService<StaffInvitations>();
        return await services.ServiceProvider.GetRequiredService<IUnitOfWork>().RunAsync(
            (transaction, cancel) => invitations.InviteAsync(transaction, Email, role, scope, cancel), Cancel);
    }

    private async Task<Result<RootAdminLink>> CreateRoot(string email)
    {
        await using var services = _worker.Services.CreateAsyncScope();
        return await ActivatorUtilities.CreateInstance<CreateRootAdminHandler>(services.ServiceProvider)
            .HandleAsync(new CreateRootAdmin(email), Cancel);
    }

    private async Task<int> Audits(string action) => (await All("auditLogs")).Count(audit => audit["action"] == action);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).SortBy(record => record["createdAt"]).ToListAsync(Cancel);

    private async Task<List<BsonDocument>> Indexes(string collection)
    {
        using var indexes = await _database.GetCollection<BsonDocument>(collection).Indexes.ListAsync(Cancel);
        return await indexes.ToListAsync(Cancel);
    }

    private sealed class OneLeakedPassword : ILeakedPasswords
    {
        public Task<bool> ContainsAsync(string password, CancellationToken cancellationToken) => Task.FromResult(password == Leaked);
    }
}
