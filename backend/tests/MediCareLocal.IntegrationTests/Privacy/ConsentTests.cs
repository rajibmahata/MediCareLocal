using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Privacy;

/// <summary>QA-PRIV-01 after the first login, and the withdrawal of every purpose, through HTTP and with the real database.</summary>
public sealed class ConsentTests : IAsyncLifetime
{
    private const string Phone = "+916000000001";
    private const string Account = "account_booking";
    private const string Whatsapp = "whatsapp_messages";
    private const string Review = "public_review";
    private const string Staff = "staff_account";

    private readonly ApiFactory _api;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;

    public ConsentTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        settings["RateLimits:otp:Requests"] = "1000";
        _api = new ApiFactory(settings);
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        _database = _mongo.GetDatabase(settings["Mongo:Database"]);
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
        await _mongo.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
        _mongo.Dispose();
    }

    [Fact]
    public async Task Notices_AreOpenToEveryone_AndTheirVersionIsAcceptedAtLogin()
    {
        using var response = await _client.GetAsync(Address("/public/consent-notices"), Cancel);

        var notices = (await Read(response)).EnumerateArray().ToList();
        Assert.Equal(12, notices.Count);
        var notice = notices.Single(n => n.GetProperty("purpose").GetString() == Account && n.GetProperty("locale").GetString() == "hi");
        await LogIn(notice.GetProperty("version").GetString());
        Assert.Equal(notice.GetProperty("version").GetString(), Assert.Single(await All("consents"))["noticeVersion"].AsString);
    }

    [Fact]
    public async Task List_ShowsTheLatestAnswerForEachPurpose()
    {
        var token = await LogIn(whatsapp: true);
        await Grant(token, Whatsapp, "hi");
        await Withdraw(token, Whatsapp);

        var consents = await List(token);

        Assert.Equal([Account, Whatsapp], consents.Select(consent => consent.GetProperty("purpose").GetString()));
        Assert.Equal([true, false], consents.Select(consent => consent.GetProperty("granted").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, consents[0].GetProperty("withdrawnAt").ValueKind);
        Assert.Equal(JsonValueKind.String, consents[1].GetProperty("withdrawnAt").ValueKind);
    }

    [Fact]
    public async Task Grant_RecordsPurposeVersionLanguageAndTime()
    {
        var token = await LogIn();

        var answer = await Grant(token, Whatsapp, "bn");

        Assert.True(answer.GetProperty("granted").GetBoolean());
        var consent = Assert.Single(await All("consents"), record => record["purpose"] == Whatsapp);
        Assert.Equal(ConsentNotices.CurrentVersion, consent["noticeVersion"].AsString);
        Assert.Equal("bn", consent["locale"].AsString);
        Assert.True(consent["grantedAt"].IsValidDateTime);
        Assert.Contains(await All("auditLogs"), audit => audit["action"] == "CONSENT_GRANTED" && audit["entityId"] == consent["_id"]);
        Assert.True(await IsGranted(token, Whatsapp));
    }

    [Fact]
    public async Task Grant_ManyTimesAtOnce_IsOneRecord()
    {
        var token = await LogIn();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Grant(token, Whatsapp)));

        Assert.Single(await All("consents"), record => record["purpose"] == Whatsapp);
    }

    [Fact]
    public async Task Grant_AfterAWithdrawal_IsANewRecordAndTheOldOneStays()
    {
        var token = await LogIn();
        await Grant(token, Whatsapp);
        await Withdraw(token, Whatsapp);
        await Grant(token, Whatsapp);

        var records = (await All("consents")).Where(record => record["purpose"] == Whatsapp).ToList();
        Assert.Equal([true, false], records.OrderBy(record => record["grantedAt"]).Select(record => record["withdrawnAt"].IsValidDateTime));
        Assert.True(await IsGranted(token, Whatsapp));
    }

    [Theory]
    [InlineData("noticeVersion", "2020-01-01", "en")]
    [InlineData("locale", null, "ta")]
    [InlineData("locale", null, null)]
    public async Task Grant_ForANoticeThatNobodyCanHaveSeen_IsRefused(string field, string? version, string? locale)
    {
        var token = await LogIn();

        using var response = await Put(token, Whatsapp, new { granted = true, noticeVersion = version ?? ConsentNotices.CurrentVersion, locale });

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal([field], error.GetProperty("fields").EnumerateObject().Select(f => f.Name));
        Assert.Single(await All("consents"));
    }

    [Theory]
    [InlineData(Whatsapp)]
    [InlineData(Review)]
    public async Task Withdraw_CountsAtOnceAndKeepsTheAccount(string purpose)
    {
        var token = await LogIn();
        await Grant(token, purpose, "en");
        await Grant(token, purpose, "hi");

        var answer = await Withdraw(token, purpose);

        Assert.False(answer.GetProperty("granted").GetBoolean());
        Assert.False(await IsGranted(token, purpose));
        Assert.True(await IsGranted(token, Account));
        Assert.Equal(2, (await All("auditLogs")).Count(audit => audit["action"] == "CONSENT_WITHDRAWN"));
        Assert.Equal("ACTIVE", Assert.Single(await All("patients"))["status"].AsString);
        Assert.Empty(await All("dataRequests"));
    }

    [Fact]
    public async Task Withdraw_WithAnOldNotice_StillWorks()
    {
        var token = await LogIn(whatsapp: true);

        using var response = await Put(token, Whatsapp, new { granted = false, noticeVersion = "2020-01-01", locale = "ta" });

        Assert.False((await Read(response)).GetProperty("granted").GetBoolean());
    }

    [Fact]
    public async Task Withdraw_Twice_GivesTheSameAnswerAndNoNewRecord()
    {
        var token = await LogIn(whatsapp: true);

        var first = await Withdraw(token, Whatsapp);
        var second = await Withdraw(token, Whatsapp);

        Assert.Equal(
            first.GetProperty("withdrawnAt").GetDateTime(), second.GetProperty("withdrawnAt").GetDateTime(), TimeSpan.FromMilliseconds(1));
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "CONSENT_WITHDRAWN");
    }

    [Theory]
    [InlineData(Account)]
    [InlineData(Whatsapp)]
    public async Task Request_ThatForgotGranted_IsNotAWithdrawal(string purpose)
    {
        var token = await LogIn(whatsapp: true);

        using var response = await Put(token, purpose, new { noticeVersion = ConsentNotices.CurrentVersion });

        await ApiErrorTests.ReadError(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(await IsGranted(token, purpose));
        Assert.Equal("ACTIVE", Assert.Single(await All("patients"))["status"].AsString);
    }

    [Fact]
    public async Task GrantWhileTheAccountCloses_NeverLeavesAConsentOnAClosedAccount()
    {
        var phones = Enumerable.Range(1, 15).Select(number => $"+9160000001{number:00}").ToList();
        foreach (var phone in phones)
        {
            var token = await LogIn(phone: phone);

            var close = Withdraw(token, Account);
            using var grant = await Put(token, Whatsapp, On());
            await close;

            Assert.Contains(grant.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            Assert.False(await IsGranted(token, Whatsapp));
        }

        Assert.Equal(phones.Count, (await All("dataRequests")).Count);
    }

    [Fact]
    public async Task Withdraw_WhatWasNeverGiven_Is404()
    {
        var token = await LogIn();

        using var response = await Put(token, Whatsapp, Off);

        await ApiErrorTests.ReadError(response, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task WithdrawAccount_ClosesItEndsEveryConsentAndStartsErasure()
    {
        var token = await LogIn(whatsapp: true);

        await Withdraw(token, Account);

        var patient = Assert.Single(await All("patients"));
        Assert.Equal("CLOSED", patient["status"].AsString);
        Assert.All(await All("consents"), consent => Assert.True(consent["withdrawnAt"].IsValidDateTime));
        var request = Assert.Single(await All("dataRequests"));
        Assert.Equal("ERASE", request["type"].AsString);
        Assert.Equal("RECEIVED", request["status"].AsString);
        Assert.Equal("PATIENT", request["subjectType"].AsString);
        Assert.Equal(patient["_id"], request["subjectId"]);
        Assert.InRange(request["dueAt"].ToUniversalTime() - DateTime.UtcNow, TimeSpan.FromDays(29.9), TimeSpan.FromDays(30));
        var actions = (await All("auditLogs")).Select(audit => audit["action"].AsString).ToList();
        Assert.Contains("PATIENT_CLOSED", actions);
        Assert.Contains("DATA_REQUEST_CREATED", actions);
    }

    [Fact]
    public async Task WithdrawAccount_ManyTimesAtOnce_StartsOneErasure()
    {
        var token = await LogIn();

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Withdraw(token, Account)));

        Assert.Single(await All("dataRequests"));
    }

    [Theory]
    [InlineData(Account)]
    [InlineData(Whatsapp)]
    public async Task ClosedAccount_CannotGiveConsentWithItsOldToken(string purpose)
    {
        var token = await LogIn();
        await Withdraw(token, Account);

        using var response = await Put(token, purpose, On());

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
    }

    [Fact]
    public async Task ClosedAccount_IsNotOpenedByALogin_WhichStartsANewAccount()
    {
        await Withdraw(await LogIn(), Account);

        using var withoutProfile = await Verify(profile: null);
        await ApiErrorTests.ReadError(withoutProfile, HttpStatusCode.UnprocessableEntity, "PROFILE_REQUIRED");

        var token = await LogIn();
        Assert.Equal(["ACTIVE", "CLOSED"], (await All("patients")).Select(patient => patient["status"].AsString).Order(StringComparer.Ordinal));
        Assert.True(Assert.Single(await List(token)).GetProperty("granted").GetBoolean());
    }

    [Fact]
    public async Task Patient_SeesAndChangesOnlyTheirOwnConsents()
    {
        var mine = await LogIn(whatsapp: true);
        var other = Token(UserRole.Patient, "65f0c0ffee65f0c0ffee65f1");

        Assert.Empty(await List(other));
        using var response = await Put(other, Whatsapp, Off);

        await ApiErrorTests.ReadError(response, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.True(await IsGranted(mine, Whatsapp));
    }

    [Fact]
    public async Task Role_CannotUseThePurposesOfAnother()
    {
        var staff = Token(UserRole.ClinicAdmin, "65f0c0ffee65f0c0ffee65f2");

        using var patientAsStaff = await Put(await LogIn(), Staff, On());
        using var staffAsPatient = await Put(staff, Whatsapp, On());

        await ApiErrorTests.ReadError(patientAsStaff, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(staffAsPatient, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    /// <summary>Change this test when clinics and doctors exist: the withdrawal must then end the listing.</summary>
    [Fact]
    public async Task StaffAccount_CannotChangeUntilAListingCanEnd()
    {
        var staff = Token(UserRole.ClinicAdmin, "65f0c0ffee65f0c0ffee65f2");

        using var grant = await Put(staff, Staff, On());
        using var withdrawal = await Put(staff, Staff, Off);

        await ApiErrorTests.ReadError(grant, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(withdrawal, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Empty(await List(staff));
    }

    [Fact]
    public async Task UnknownPurpose_IsRefused()
    {
        using var response = await Put(await LogIn(), "marketing", On());

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task WithoutALogin_ConsentsAreClosed()
    {
        using var list = await _client.GetAsync(Address("/me/consents"), Cancel);
        using var set = await _client.PutAsJsonAsync(Address($"/me/consents/{Whatsapp}"), On(), Cancel);

        await ApiErrorTests.ReadError(list, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await ApiErrorTests.ReadError(set, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    private static object Off => new { granted = false, noticeVersion = ConsentNotices.CurrentVersion };

    private static object On(string locale = "en") => new { granted = true, noticeVersion = ConsentNotices.CurrentVersion, locale };

    private static Uri Address(string path) => new($"/api/v1{path}", UriKind.Relative);

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private async Task<HttpResponseMessage> Put(string token, string purpose, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, Address($"/me/consents/{purpose}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request, Cancel);
    }

    private async Task<JsonElement> Grant(string token, string purpose, string locale = "en")
    {
        using var response = await Put(token, purpose, On(locale));
        return await Read(response);
    }

    private async Task<JsonElement> Withdraw(string token, string purpose)
    {
        using var response = await Put(token, purpose, Off);
        return await Read(response);
    }

    private async Task<List<JsonElement>> List(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Address("/me/consents"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _client.SendAsync(request, Cancel);
        return [.. (await Read(response)).EnumerateArray()];
    }

    private Task<bool> IsGranted(string token, string purpose) =>
        _api.Services.GetRequiredService<IConsentLookup>().IsGrantedAsync(
            ConsentSubject.Patient, new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(token).Subject, purpose, Cancel);

    private string Token(UserRole role, string userId) =>
        _api.Services.GetRequiredService<IAccessTokens>().Issue(userId, role).Token;

    private async Task<string> LogIn(string? noticeVersion = null, bool whatsapp = false, string phone = Phone)
    {
        using var response = await Verify(new
        {
            name = "Asha Rao",
            email = "asha@example.com",
            adultConfirmed = true,
            noticeVersion = noticeVersion ?? ConsentNotices.CurrentVersion,
            whatsappConsent = whatsapp,
        }, phone);
        return (await Read(response)).GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpResponseMessage> Verify(object? profile, string phone = Phone)
    {
        using var response = await _client.PostAsJsonAsync(Address("/auth/otp"), new { phone }, Cancel);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var challengeId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("challengeId").GetString();
        var code = (await All("fakeMessages"))[^1]["text"].AsString[..6];
        return await _client.PostAsJsonAsync(Address("/auth/otp/verify"), new { challengeId, code, profile }, Cancel);
    }

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).SortBy(record => record["createdAt"]).ToListAsync(Cancel);
}
