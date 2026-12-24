using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using MediCareLocal.Application.Privacy;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Auth;

/// <summary>QA-AUTH-01, through HTTP and with the real database.</summary>
public sealed class PatientLoginTests : IAsyncLifetime
{
    private readonly ShiftedTime _time = new();
    private readonly string _phone = NewPhone();
    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;

    public PatientLoginTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        settings["RateLimits:otp:Requests"] = "1000";
        _factory = new ApiFactory(settings);
        _api = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_time)));
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        _database = _mongo.GetDatabase(settings["Mongo:Database"]);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static object Profile => new
    {
        name = " Asha Rao ",
        email = "asha@example.com",
        adultConfirmed = true,
        noticeVersion = ConsentNotices.CurrentVersion,
        locale = "bn",
    };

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
        await _mongo.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
        _mongo.Dispose();
    }

    [Fact]
    public async Task FirstLogin_WithProfile_CreatesPatientAndConsentAndLogsIn()
    {
        var (challenge, code) = await RequestCode();

        using var response = await Verify(challenge, code, Profile);

        var session = await ReadSession(response);
        Assert.Equal("PATIENT", session.GetProperty("role").GetString());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString().Split(',')[0]);
        var lifetime = session.GetProperty("expiresAt").GetDateTimeOffset() - DateTimeOffset.UtcNow;
        Assert.InRange(lifetime, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));

        var patient = Assert.Single(await All("patients"));
        Assert.Equal(PatientOf(session), patient["_id"].ToString());
        Assert.Equal("Asha Rao", patient["name"].AsString);
        Assert.Equal("asha@example.com", patient["email"].AsString);
        Assert.Equal(_phone, patient["phone"].AsString);
        Assert.Equal("bn", patient["locale"].AsString);
        Assert.Equal("ACTIVE", patient["status"].AsString);
        Assert.True(patient["adultConfirmedAt"].IsValidDateTime);
        Assert.True(patient["phoneVerifiedAt"].IsValidDateTime);

        var consent = Assert.Single(await All("consents"));
        Assert.Equal("account_booking", consent["purpose"].AsString);
        Assert.Equal("PATIENT", consent["subjectType"].AsString);
        Assert.Equal(patient["_id"], consent["subjectId"]);
        Assert.Equal(ConsentNotices.CurrentVersion, consent["noticeVersion"].AsString);
        Assert.Equal("bn", consent["locale"].AsString);
        Assert.True(consent["grantedAt"].IsValidDateTime);
        Assert.True(consent["withdrawnAt"].IsBsonNull);

        var actions = (await LoginAudits()).Select(audit => audit["action"].AsString).Order(StringComparer.Ordinal);
        Assert.Equal(["CONSENT_GRANTED", "OTP_REQUESTED", "PATIENT_CREATED", "PATIENT_LOGGED_IN"], actions);
    }

    [Fact]
    public async Task FirstLogin_WithWhatsappChoice_RecordsASecondConsent()
    {
        var (challenge, code) = await RequestCode();
        using var response = await Verify(
            challenge, code, new { name = "Asha", email = "asha@example.com", adultConfirmed = true, noticeVersion = ConsentNotices.CurrentVersion, whatsappConsent = true });
        await ReadSession(response);

        var purposes = (await All("consents")).Select(consent => consent["purpose"].AsString).Order(StringComparer.Ordinal);
        Assert.Equal(["account_booking", "whatsapp_messages"], purposes);
        Assert.Equal("en", Assert.Single(await All("patients"))["locale"].AsString);
    }

    [Fact]
    public async Task FirstLogin_WithoutProfile_AsksForItAndTheSameCodeStillWorks()
    {
        var (challenge, code) = await RequestCode();

        using var first = await Verify(challenge, code);
        await ApiErrorTests.ReadError(first, HttpStatusCode.UnprocessableEntity, "PROFILE_REQUIRED");
        Assert.Empty(await All("patients"));

        using var second = await Verify(challenge, code, Profile);
        await ReadSession(second);
    }

    [Theory]
    [InlineData("name", "A")]
    [InlineData("name", null)]
    [InlineData("name", "Asha\nRao")]
    [InlineData("email", "asha")]
    [InlineData("email", "asha@example")]
    [InlineData("adultConfirmed", false)]
    [InlineData("noticeVersion", "")]
    [InlineData("noticeVersion", "2020-01-01")]
    [InlineData("locale", "ta")]
    public async Task FirstLogin_WithAProfileThatIsNotComplete_IsRefusedAndNamesTheField(string field, object? value)
    {
        var (challenge, code) = await RequestCode();
        var profile = JsonSerializer.SerializeToNode(Profile)!.AsObject();
        profile[field] = JsonSerializer.SerializeToNode(value);

        using var refused = await Verify(challenge, code, profile);

        var error = await ApiErrorTests.ReadError(refused, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal([$"profile.{field}"], error.GetProperty("fields").EnumerateObject().Select(f => f.Name));
        Assert.Empty(await All("patients"));
        Assert.Empty(await All("consents"));

        if (field == "locale")
        {
            return;
        }

        profile.Remove(field);
        using var missing = await Verify(challenge, code, profile);
        await ApiErrorTests.ReadError(missing, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task SecondLogin_NeedsNoProfileAndKeepsThePatient()
    {
        var first = await LogIn(Profile);
        var second = await LogIn(profile: null);
        var third = await LogIn(new { name = "Someone Else", email = "other@example.com", adultConfirmed = true, noticeVersion = ConsentNotices.CurrentVersion });

        Assert.Equal(first, second);
        Assert.Equal(first, third);
        Assert.Equal("Asha Rao", Assert.Single(await All("patients"))["name"].AsString);
        Assert.Single(await All("consents"));
    }

    [Fact]
    public async Task Code_AfterFiveWrongTries_IsRefusedEvenWhenRight()
    {
        var (challenge, code) = await RequestCode();
        for (var i = 0; i < 5; i++)
        {
            await AssertRefused(challenge, Wrong(code));
        }

        await AssertRefused(challenge, code, Profile);
        Assert.Empty(await All("patients"));
        Assert.Equal(5, (await All("auditLogs")).Count(audit => audit["action"] == "OTP_REFUSED"));
    }

    [Fact]
    public async Task Code_AfterFourWrongTries_StillWorks()
    {
        var (challenge, code) = await RequestCode();
        for (var i = 0; i < 4; i++)
        {
            await AssertRefused(challenge, Wrong(code));
        }

        using var response = await Verify(challenge, code, Profile);
        await ReadSession(response);
    }

    [Fact]
    public async Task Code_WithManyWrongTriesAtOnce_CountsNoMoreThanFive()
    {
        var (challenge, code) = await RequestCode();

        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => AssertRefused(challenge, Wrong(code))));

        Assert.Equal(5, Assert.Single(await All("otpChallenges"))["attempts"].AsInt32);
        await AssertRefused(challenge, code, Profile);
    }

    [Fact]
    public async Task Code_AfterFiveMinutes_IsRefused()
    {
        var (challenge, code) = await RequestCode();

        _time.Shift = TimeSpan.FromMinutes(5);

        await AssertRefused(challenge, code, Profile);
    }

    [Fact]
    public async Task Code_JustBeforeFiveMinutes_Works()
    {
        var (challenge, code) = await RequestCode();

        _time.Shift = TimeSpan.FromMinutes(4.5);

        using var response = await Verify(challenge, code, Profile);
        await ReadSession(response);
    }

    [Fact]
    public async Task Code_WhenReused_IsRefused()
    {
        var (challenge, code) = await RequestCode();
        using var response = await Verify(challenge, code, Profile);
        await ReadSession(response);

        await AssertRefused(challenge, code);
    }

    [Fact]
    public async Task Code_UsedTwiceAtOnce_LogsInOnce()
    {
        var (challenge, code) = await RequestCode();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Verify(challenge, code, Profile)));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.BadRequest));
        Assert.Single(await All("patients"));
        Array.ForEach(responses, response => response.Dispose());
    }

    [Fact]
    public async Task FirstLogin_WithTwoCodesAtOnce_CreatesOnePatient()
    {
        var one = await RequestCode();
        var two = await RequestCode();

        using var first = Verify(one.Challenge, one.Code, Profile);
        using var second = Verify(two.Challenge, two.Code, Profile);
        var sessions = new[] { await ReadSession(await first), await ReadSession(await second) };

        Assert.Equal(PatientOf(sessions[0]), PatientOf(sessions[1]));
        Assert.Single(await All("patients"));
    }

    [Theory]
    [InlineData("65f0c0ffee65f0c0ffee65f0")]
    [InlineData("nonsense")]
    public Task Code_ForAnUnknownChallenge_IsRefused(string challenge) => AssertRefused(challenge, "123456");

    [Fact]
    public async Task Code_OfAnotherPhone_IsRefused()
    {
        var mine = await RequestCode();
        var other = await RequestCode(NewPhone());

        await AssertRefused(mine.Challenge, other.Code == mine.Code ? Wrong(mine.Code) : other.Code, Profile);
    }

    [Fact]
    public async Task FourthCode_In15Minutes_Is429UntilTheFirstOneIs15MinutesOld()
    {
        await RequestCode();
        _time.Shift = TimeSpan.FromMinutes(5);
        await RequestCode();
        await RequestCode();

        using var refused = await Request(_phone);
        await ApiErrorTests.ReadError(refused, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromMinutes(9), TimeSpan.FromMinutes(10));
        Assert.Equal(3, (await All("fakeMessages")).Count);
        await RequestCode(NewPhone());

        _time.Shift = TimeSpan.FromMinutes(15.1);
        await RequestCode();
        using var again = await Request(_phone);
        Assert.Equal(HttpStatusCode.TooManyRequests, again.StatusCode);
    }

    [Fact]
    public async Task ManyCodesAtOnce_SendNoMoreThanThree()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Request(_phone)));

        Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.Accepted));
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.TooManyRequests));
        Assert.Equal(3, (await All("fakeMessages")).Count);
        Array.ForEach(responses, response => response.Dispose());
    }

    [Fact]
    public async Task KnownAndUnknownPhone_GetTheSameAnswer()
    {
        await LogIn(Profile);

        using var known = await Request(_phone);
        using var unknown = await Request(NewPhone());

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(["challengeId", "expiresAt"], await Names(known));
        Assert.Equal(["challengeId", "expiresAt"], await Names(unknown));
        static async Task<string[]> Names(HttpResponseMessage response) =>
            [.. (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).EnumerateObject().Select(property => property.Name)];
    }

    [Theory]
    [InlineData("9876543210")]
    [InlineData("+911234567890")]
    [InlineData("+9198765432100")]
    [InlineData("+919876543210\n")]
    [InlineData("+91९८७६५४३२१०")]
    [InlineData(null)]
    public async Task Phone_ThatIsNotAnIndianMobile_Is422(string? phone)
    {
        using var response = await Request(phone);

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.True(error.GetProperty("fields").TryGetProperty("phone", out _));
        Assert.Empty(await All("fakeMessages"));
    }

    [Fact]
    public async Task Database_HoldsCodeAndPhoneOfTheChallengeOnlyProtected()
    {
        var (_, code) = await RequestCode();

        var challenge = Assert.Single(await All("otpChallenges"));
        Assert.Matches("^[0-9a-f]{64}$", challenge["codeHash"].AsString);
        foreach (var record in new[] { challenge, Assert.Single(await All("otpSendLimits")), Assert.Single(await LoginAudits()) })
        {
            Assert.All(record.Elements, element => Assert.NotEqual(code, element.Value.ToString()));
            Assert.DoesNotContain(_phone[3..], record.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task FakeSender_GetsTheCodeForTheRightPhone()
    {
        await RequestCode();

        var message = Assert.Single(await All("fakeMessages"));
        Assert.Equal("SMS", message["channel"].AsString);
        Assert.Equal(_phone, message["to"].AsString);
        Assert.Equal("otp_code", message["template"].AsString);
        Assert.Matches("^[0-9]{6} is your .+ code", message["text"].AsString);
    }

    [Fact]
    public async Task Production_WithTheFakeSender_NeverStoresACodeAsText()
    {
        await using var production = _api.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = production.CreateClient();

        using var response = await client.PostAsJsonAsync(Address("/api/v1/auth/otp"), new { phone = _phone }, Cancel);

        await ApiErrorTests.ReadError(response, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.Empty(await All("fakeMessages"));
    }

    [Fact]
    public void Production_WithTheExampleKey_DoesNotStart()
    {
        using var production = _api.WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .UseSetting("Jwt:SigningKey", "change-me-at-least-32-characters-long"));

        var error = Assert.ThrowsAny<Exception>(() => production.CreateClient());

        Assert.Contains("Jwt:SigningKey", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Indexes_KeepOneActivePatientPerPhoneAndDeleteOldChallenges()
    {
        var phone = Assert.Single(await Indexes("patients"), index => index["name"] == "phone_1");
        Assert.True(phone["unique"].AsBoolean);
        Assert.Equal(new BsonDocument("status", "ACTIVE"), phone["partialFilterExpression"].AsBsonDocument);

        Assert.Equal(300, Assert.Single(await Indexes("otpChallenges"), index => index["name"] == "expiresAt_1")["expireAfterSeconds"].ToInt32());
        Assert.Equal(0, Assert.Single(await Indexes("otpSendLimits"), index => index["name"] == "expiresAt_1")["expireAfterSeconds"].ToInt32());
    }

    private static string NewPhone() =>
        "+91" + (6_000_000_000 + RandomNumberGenerator.GetInt32(int.MaxValue)).ToString(CultureInfo.InvariantCulture);

    private static string Wrong(string code) => code == "000000" ? "000001" : "000000";

    private static Uri Address(string path) => new(path, UriKind.Relative);

    private static string PatientOf(JsonElement session) =>
        new JsonWebToken(session.GetProperty("accessToken").GetString()).Subject;

    private static async Task<JsonElement> ReadSession(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private Task<HttpResponseMessage> Request(string? phone) =>
        _client.PostAsJsonAsync(Address("/api/v1/auth/otp"), new { phone }, Cancel);

    private Task<HttpResponseMessage> Verify(string challengeId, string code, object? profile = null) =>
        _client.PostAsJsonAsync(Address("/api/v1/auth/otp/verify"), new { challengeId, code, profile }, Cancel);

    private async Task AssertRefused(string challengeId, string code, object? profile = null)
    {
        using var response = await Verify(challengeId, code, profile);
        await ApiErrorTests.ReadError(response, HttpStatusCode.BadRequest, "OTP_INVALID");
    }

    private async Task<(string Challenge, string Code)> RequestCode(string? phone = null)
    {
        phone ??= _phone;
        using var response = await Request(phone);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var message = (await All("fakeMessages")).Last(message => message["to"] == phone);
        return (answer.GetProperty("challengeId").GetString()!, message["text"].AsString[..6]);
    }

    private async Task<string> LogIn(object? profile)
    {
        var (challenge, code) = await RequestCode();
        using var response = await Verify(challenge, code, profile);
        return PatientOf(await ReadSession(response));
    }

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).SortBy(record => record["_id"]).ToListAsync(Cancel);

    // The migrations audit what they create too, such as the starting categories.
    private async Task<List<BsonDocument>> LoginAudits() =>
        [.. (await All("auditLogs")).Where(audit => audit["actorType"] != "SYSTEM")];

    private async Task<List<BsonDocument>> Indexes(string collection)
    {
        using var indexes = await _database.GetCollection<BsonDocument>(collection).Indexes.ListAsync(Cancel);
        return await indexes.ToListAsync(Cancel);
    }
}
