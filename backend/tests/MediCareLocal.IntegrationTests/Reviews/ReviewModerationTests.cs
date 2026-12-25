using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Reviews;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Bookings;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Reviews;

/// <summary>QA-REV-02 and QA-REV-03: reply, hide and show, and the lists of reviews. Through HTTP and with the real database.</summary>
public sealed class ReviewModerationTests : IAsyncLifetime
{
    private readonly ApiFactory _api;
    private readonly string _name = $"test-{Guid.NewGuid():N}";
    private readonly TenantOwner _doctor = TenantOwner.New(UserRole.Doctor);
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;

    public ReviewModerationTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = _name;
        _api = new ApiFactory(settings);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private TenantOwner Clinic => _doctor with { Role = UserRole.ClinicAdmin, StaffUserId = EntityId.New() };

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient(new() { HandleCookies = false });
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        await TenantCases.SaveActiveLink(_database, _doctor);
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_name, CancellationToken.None);
        _client.Dispose();
        await _api.DisposeAsync();
    }

    /// <summary>QA-REV-03. The average has one decimal, so 3.67 is shown as 3.7.</summary>
    [Fact]
    public async Task Hide_KeepsTheRating_AndTheProfileSaysHowManyAreHidden()
    {
        await Save(5);
        await Save(5);
        var worst = await Save(1);

        var answer = await Read(await SetVisible(worst, false), HttpStatusCode.OK);

        Assert.Equal(["hideLimit", "hidesUsed", "visible"], answer.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        AssertVisibility(answer, visible: false, used: 1, limit: 10);
        await AssertDoctor(hidden: 1, used: 1, sum: 11, count: 3);

        var profile = await Read(await Get($"public/doctors/{await Slug()}"), HttpStatusCode.OK);
        Assert.Equal(3.7, profile.GetProperty("ratingAverage").GetDouble());
        Assert.Equal(3, profile.GetProperty("ratingCount").GetInt32());
        Assert.Equal(1, profile.GetProperty("hiddenReviewCount").GetInt32());

        var list = await PublicList();
        Assert.Equal(1, list.GetProperty("hiddenCount").GetInt32());
        Assert.DoesNotContain(worst.Id.ToString(), Ids(list));
        Assert.Equal(2, Ids(list).Count);
    }

    [Fact]
    public async Task Hide_SavesWhoAndWhen_AndAuditsBothRecords()
    {
        var review = await Save(1, "A private matter");

        using var response = await SetVisible(review, false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = Assert.Single(await All("reviews"));
        Assert.False(stored["visible"].AsBoolean);
        Assert.Equal(_doctor.StaffUserId, stored["hiddenBy"].ToString());
        Assert.InRange(stored["hiddenAt"].ToUniversalTime(), DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        var audits = await Audits();
        Assert.Equal(["REVIEW_HIDDEN", "DOCTOR_HIDE_USED"], audits.Select(entry => entry["action"].AsString));
        Assert.DoesNotContain("private matter", audits.ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Show_DoesNotGiveTheHideBack()
    {
        var review = await Save(1);
        using var hidden = await SetVisible(review, false);

        var shown = await Read(await SetVisible(review, true), HttpStatusCode.OK);

        AssertVisibility(shown, visible: true, used: 1, limit: 10);
        await AssertDoctor(hidden: 0, used: 1, sum: 1, count: 1);
        var stored = Assert.Single(await All("reviews"));
        Assert.True(stored["hiddenBy"].IsBsonNull && stored["hiddenAt"].IsBsonNull);

        AssertVisibility(await Read(await SetVisible(review, false), HttpStatusCode.OK), visible: false, used: 2, limit: 10);
        await AssertDoctor(hidden: 1, used: 2, sum: 1, count: 1);
    }

    [Fact]
    public async Task TheEleventhHide_IsRefused_AlsoAfterShowingOne()
    {
        var reviews = await SaveMany(11);
        foreach (var review in reviews.Take(10))
        {
            using var hidden = await SetVisible(review, false);
            Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        }

        using var eleventh = await SetVisible(reviews[10], false);
        await ApiErrorTests.ReadError(eleventh, HttpStatusCode.Conflict, "HIDE_LIMIT_REACHED");
        Assert.True((await Stored(reviews[10]))["visible"].AsBoolean);

        using var shown = await SetVisible(reviews[0], true);
        using var again = await SetVisible(reviews[0], false);
        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        await ApiErrorTests.ReadError(again, HttpStatusCode.Conflict, "HIDE_LIMIT_REACHED");
        await AssertDoctor(hidden: 9, used: 10, sum: 11, count: 11);
    }

    [Fact]
    public async Task Hide_WhenTwoArriveAtOnceAndOneIsLeft_OnlyOneSucceeds()
    {
        // Two clinics of one doctor, because they share the limit.
        var otherClinic = Clinic with { ClinicId = EntityId.New() };
        await TenantCases.SaveActiveLink(_database, otherClinic);
        for (var round = 0; round < 20; round++)
        {
            await SetDoctor("hideActionsUsed", 9);
            var (here, there) = (await Save(1), await ReviewData.Save(_database, otherClinic, 1));

            var answers = await Task.WhenAll(SetVisible(here, false, Clinic), SetVisible(there, false, otherClinic));

            Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
            await ApiErrorTests.ReadError(
                answers.Single(answer => answer.StatusCode != HttpStatusCode.OK), HttpStatusCode.Conflict, "HIDE_LIMIT_REACHED");
            Assert.Equal(10, (await Doctor())["hideActionsUsed"].AsInt32);
            Assert.Equal(round + 1, (await All("reviews")).Count(review => !review["visible"].AsBoolean));
        }
    }

    [Fact]
    public async Task Hide_TheSameReviewManyTimesAtOnce_UsesOneHide()
    {
        for (var round = 1; round <= 5; round++)
        {
            var review = await Save(1);

            var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SetVisible(review, false)));
            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
            AssertVisibility(await Read(await SetVisible(review, false), HttpStatusCode.OK), visible: false, used: round, limit: 10);

            await AssertDoctor(hidden: round, used: round, sum: round, count: round);
        }
    }

    [Fact]
    public async Task Show_AVisibleReview_ChangesNothing()
    {
        AssertVisibility(await Read(await SetVisible(await Save(5), true), HttpStatusCode.OK), visible: true, used: 0, limit: 10);

        await AssertDoctor(hidden: 0, used: 0, sum: 5, count: 1);
        Assert.Empty(await Audits());
    }

    [Fact]
    public async Task Hide_FollowsTheLimitInTheSettings()
    {
        await _database.GetCollection<BsonDocument>("settings").InsertOneAsync(
            new BsonDocument { ["_id"] = "reviews.hideLimit", ["value"] = 1 }, cancellationToken: Cancel);
        var reviews = await SaveMany(2);

        AssertVisibility(await Read(await SetVisible(reviews[0], false), HttpStatusCode.OK), visible: false, used: 1, limit: 1);
        using var second = await SetVisible(reviews[1], false);

        await ApiErrorTests.ReadError(second, HttpStatusCode.Conflict, "HIDE_LIMIT_REACHED");
    }

    [Fact]
    public async Task Reply_IsPublic_AndANewOneReplacesIt()
    {
        var review = await Save(4);

        var first = await Read(await Reply(review, "  Thank you\nfor coming <b>  "), HttpStatusCode.OK);
        Assert.Equal("Thank you\nfor coming <b>", first.GetProperty("reply").GetProperty("text").GetString());
        Assert.Equal(["at", "text"], first.GetProperty("reply").EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));

        using var second = await Reply(review, "See you", Clinic);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var shown = Assert.Single((await PublicList()).GetProperty("items").EnumerateArray().ToList());
        Assert.Equal("See you", shown.GetProperty("reply").GetProperty("text").GetString());
        var audits = await Audits();
        Assert.Equal(["REVIEW_REPLIED", "REVIEW_REPLIED"], audits.Select(entry => entry["action"].AsString));
        Assert.DoesNotContain("Thank you", audits.ToJson(), StringComparison.Ordinal);
        await AssertDoctor(hidden: 0, used: 0, sum: 4, count: 1);
    }

    /// <summary>QA-REV-02. The clinic has the same doctor, but the visit was somewhere else.</summary>
    [Fact]
    public async Task Unrelated_ClinicOrDoctor_CannotReplyHideOrSee()
    {
        var review = await Save(1);
        var otherClinic = Clinic with { ClinicId = EntityId.New() };
        await TenantCases.SaveActiveLink(_database, otherClinic);
        var otherDoctor = _doctor with { DoctorId = EntityId.New() };

        foreach (var stranger in new[] { otherClinic, otherDoctor })
        {
            using var reply = await Reply(review, "Mine", stranger);
            using var hide = await SetVisible(review, false, stranger);
            await ApiErrorTests.ReadError(reply, HttpStatusCode.NotFound, "NOT_FOUND");
            await ApiErrorTests.ReadError(hide, HttpStatusCode.NotFound, "NOT_FOUND");
            Assert.Empty(Ids(await OwnList(stranger)));
        }

        Assert.True((await Stored(review))["reply"].IsBsonNull);
        await AssertDoctor(hidden: 0, used: 0, sum: 1, count: 1);
    }

    [Theory]
    [InlineData(UserRole.Patient)]
    [InlineData(UserRole.FrontDesk)]
    public async Task OtherRoles_AreRefused(UserRole role)
    {
        var review = await Save(1);
        var caller = _doctor with { Role = role };

        using var reply = await Reply(review, "Hello", caller);
        using var hide = await SetVisible(review, false, caller);
        using var list = await Send(HttpMethod.Get, "reviews", caller: caller);

        await ApiErrorTests.ReadError(reply, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(hide, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(list, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task WithoutALogin_IsRefused()
    {
        var review = await Save(1);

        using var reply = await _client.PutAsJsonAsync($"/api/v1/reviews/{review.Id}/reply", new { text = "Hello" }, Cancel);
        using var hide = await _client.PutAsJsonAsync($"/api/v1/reviews/{review.Id}/visibility", new { visible = false }, Cancel);

        await ApiErrorTests.ReadError(reply, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await ApiErrorTests.ReadError(hide, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Theory]
    [InlineData("reply", """{ "text": "   " }""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("reply", """{ }""", HttpStatusCode.BadRequest)]
    [InlineData("reply", """{ "text": null }""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("reply", """{ "text": "Hi", "diagnosis": "x" }""", HttpStatusCode.BadRequest)]
    [InlineData("visibility", """{ }""", HttpStatusCode.BadRequest)]
    [InlineData("visibility", """{ "visible": false, "reason": "x" }""", HttpStatusCode.BadRequest)]
    public async Task ABodyThatIsNotInTheContract_IsRefused(string path, string body, HttpStatusCode status)
    {
        var review = await Save(1);
        using var content = new StringContent(body, System.Net.Http.Headers.MediaTypeHeaderValue.Parse("application/json"));

        using var response = await SendAs(_doctor, new HttpRequestMessage(HttpMethod.Put, $"/api/v1/reviews/{review.Id}/{path}") { Content = content });

        await ApiErrorTests.ReadError(response, status, "VALIDATION_FAILED");
        await AssertDoctor(hidden: 0, used: 0, sum: 1, count: 1);
    }

    [Fact]
    public async Task Reply_AllowsUpTo1000Characters_AndNeedsAReviewThatExists()
    {
        var review = await Save(5);

        using var longest = await Reply(review, new string('a', 1_000));
        using var tooLong = await Reply(review, new string('a', 1_001));
        using var unknown = await Send(HttpMethod.Put, $"reviews/{EntityId.New()}/reply", new { text = "Hello" });
        using var nonsense = await Send(HttpMethod.Put, "reviews/nonsense/reply", new { text = "Hello" });
        using var hideNonsense = await Send(HttpMethod.Put, "reviews/nonsense/visibility", new { visible = false });

        Assert.Equal(HttpStatusCode.OK, longest.StatusCode);
        await ApiErrorTests.ReadError(tooLong, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        await ApiErrorTests.ReadError(unknown, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(nonsense, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(hideNonsense, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task PublicList_PagesFromTheNewest_AlsoWhenTimesAreEqualOrOneGetsHidden()
    {
        var same = DateTime.UtcNow.AddDays(-1);
        var reviews = new List<ReviewDocument>();
        for (var i = 0; i < 5; i++)
        {
            reviews.Add(await ReviewData.Save(_database, _doctor, createdAt: i < 3 ? same : same.AddHours(i)));
        }

        var expected = reviews.OrderByDescending(review => review.CreatedAt).ThenByDescending(review => review.Id).Select(review => review.Id.ToString()).ToList();
        var first = await PublicList("?limit=2");
        using var hidden = await SetVisible(reviews.Single(review => review.Id.ToString() == expected[1]), false);
        var second = await PublicList($"?limit=2&cursor={first.GetProperty("nextCursor").GetString()}");
        var last = await PublicList($"?limit=2&cursor={second.GetProperty("nextCursor").GetString()}");

        Assert.Equal(expected, [.. Ids(first), .. Ids(second), .. Ids(last)]);
        Assert.Equal(JsonValueKind.Null, last.GetProperty("nextCursor").ValueKind);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=51")]
    [InlineData("cursor=nonsense")]
    [InlineData("cursor=0123456789abcdef01234567")]
    public async Task Lists_RefuseABadPage(string query)
    {
        using var open = await Get($"public/doctors/{await Slug()}/reviews?{query}");
        using var own = await Send(HttpMethod.Get, $"reviews?{query}");

        await ApiErrorTests.ReadError(open, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        await ApiErrorTests.ReadError(own, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("SUSPENDED")]
    [InlineData("CLOSED")]
    public async Task PublicList_OfADoctorWhoIsNotPublic_Is404(string status)
    {
        await Save(5);
        await SetDoctor("verificationStatus", status);

        using var response = await Get($"public/doctors/{await Slug()}/reviews");
        using var unknown = await Get("public/doctors/nobody/reviews");

        await ApiErrorTests.ReadError(response, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(unknown, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task PublicList_HasOnlyWhatIsInTheContract()
    {
        await Save(4, "Kind");
        await ReviewData.Save(_database, _doctor with { DoctorId = EntityId.New() }, text: "Of another doctor");

        var item = Assert.Single((await PublicList()).GetProperty("items").EnumerateArray().ToList());

        Assert.Equal(
            ["author", "createdAt", "id", "rating", "reply", "text", "visible"],
            item.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(("Kind", "Meena D."), (item.GetProperty("text").GetString(), item.GetProperty("author").GetString()));
    }

    [Fact]
    public async Task OwnList_AlsoHasHiddenReviews_WithTheHidesOfEachDoctor()
    {
        var hidden = await Save(1);
        var colleague = Clinic with { DoctorId = EntityId.New() };
        await TenantCases.SaveActiveLink(_database, colleague);
        var other = await ReviewData.Save(_database, colleague);
        using var hide = await SetVisible(hidden, false);

        var ofDoctor = await OwnList(_doctor);
        var ofClinic = await OwnList(Clinic);

        Assert.Equal([hidden.Id.ToString()], Ids(ofDoctor));
        Assert.Equal(10, ofDoctor.GetProperty("hideLimit").GetInt32());
        Assert.Equal([other.Id.ToString(), hidden.Id.ToString()], Ids(ofClinic));
        var items = ofClinic.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([0, 1], items.Select(item => item.GetProperty("hidesUsed").GetInt32()));
        Assert.Equal([true, false], items.Select(item => item.GetProperty("visible").GetBoolean()));
        Assert.Equal([colleague.DoctorId, _doctor.DoctorId], items.Select(item => item.GetProperty("doctorId").GetString()));
        Assert.Equal((await Doctor())["name"].AsString, items[1].GetProperty("doctorName").GetString());
    }

    /// <summary>A reply can name the patient or repeat the text, so it goes with them, and no new one comes.</summary>
    [Theory]
    [InlineData(ConsentPurposes.PublicReview)]
    [InlineData(ConsentPurposes.AccountBooking)]
    public async Task WithdrawalOfTheConsent_RemovesTheReply_AndStopsNewOnes(string purpose)
    {
        var patient = await PatientWhoReviews();
        var review = await ReviewData.Save(_database, patient, 2, "Long waiting");
        using var reply = await Reply(review, "Dear Meena, we are sorry");
        var before = Assert.Single((await OwnList(_doctor)).GetProperty("items").EnumerateArray().ToList());

        using var withdrawal = await Withdraw(patient, purpose);
        using var late = await Reply(review, "Dear Meena, again", Clinic);

        Assert.True(before.GetProperty("canReply").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, withdrawal.StatusCode);
        await ApiErrorTests.ReadError(late, HttpStatusCode.Conflict, "REVIEW_NOT_ALLOWED");
        var stored = await Stored(review);
        Assert.True(stored["text"].IsBsonNull && stored["reply"].IsBsonNull);
        Assert.Equal(2, stored["rating"].AsInt32);
        Assert.False(Assert.Single((await OwnList(_doctor)).GetProperty("items").EnumerateArray().ToList()).GetProperty("canReply").GetBoolean());
        var removed = Assert.Single(await Audits(), entry => entry["action"] == "REVIEW_TEXT_REMOVED");
        Assert.Contains("reply", removed["changedFields"].AsBsonArray.Select(field => field.AsString));
    }

    [Fact]
    public async Task WithdrawalOfTheConsent_WhileAReplyIsWritten_LeavesNoReply()
    {
        for (var round = 0; round < 20; round++)
        {
            var patient = await PatientWhoReviews();
            var review = await ReviewData.Save(_database, patient);

            var reply = Reply(review, "Dear Meena");
            var withdrawal = Withdraw(patient, ConsentPurposes.PublicReview);
            await Task.WhenAll(reply, withdrawal);

            Assert.Equal(HttpStatusCode.OK, (await withdrawal).StatusCode);
            Assert.Contains((await reply).StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            Assert.True((await Stored(review))["reply"].IsBsonNull);
        }
    }

    [Fact]
    public async Task NoEndpoint_DeletesAReview()
    {
        var review = await Save(1);

        using var response = await Send(HttpMethod.Delete, $"reviews/{review.Id}");

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.DoesNotContain(
            _api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>(),
            endpoint => endpoint.RoutePattern.RawText!.Contains("review", StringComparison.OrdinalIgnoreCase)
                && endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains("DELETE"));
        Assert.Single(await All("reviews"));
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode status)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        }
    }

    private static void AssertVisibility(JsonElement answer, bool visible, int used, int limit) =>
        Assert.Equal(
            (visible, used, limit),
            (answer.GetProperty("visible").GetBoolean(), answer.GetProperty("hidesUsed").GetInt32(), answer.GetProperty("hideLimit").GetInt32()));

    private static List<string> Ids(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetString()!)];

    private Task<ReviewDocument> Save(int rating, string? text = "Good") => ReviewData.Save(_database, _doctor, rating, text);

    private async Task<TenantOwner> PatientWhoReviews()
    {
        var patient = _doctor with { Role = UserRole.Patient, PatientId = EntityId.New() };
        await BookingData.SavePatient(_database, patient.PatientId);
        await TenantCases.SaveConsent(_database, patient, ConsentPurposes.AccountBooking);
        await TenantCases.SaveConsent(_database, patient, ConsentPurposes.PublicReview);
        return patient;
    }

    private Task<HttpResponseMessage> Withdraw(TenantOwner patient, string purpose) =>
        Send(HttpMethod.Put, $"me/consents/{purpose}", new { granted = false, noticeVersion = ConsentNotices.CurrentVersion }, patient);

    private async Task<List<ReviewDocument>> SaveMany(int count)
    {
        var reviews = new List<ReviewDocument>();
        for (var i = 0; i < count; i++)
        {
            reviews.Add(await Save(1));
        }

        return reviews;
    }

    private Task<HttpResponseMessage> SetVisible(ReviewDocument review, bool visible, TenantOwner? caller = null) =>
        Send(HttpMethod.Put, $"reviews/{review.Id}/visibility", new { visible }, caller);

    private Task<HttpResponseMessage> Reply(ReviewDocument review, string text, TenantOwner? caller = null) =>
        Send(HttpMethod.Put, $"reviews/{review.Id}/reply", new { text }, caller);

    private Task<HttpResponseMessage> Get(string path) => _client.GetAsync($"/api/v1/{path}", Cancel);

    private async Task<JsonElement> PublicList(string query = "") =>
        await Read(await Get($"public/doctors/{await Slug()}/reviews{query}"), HttpStatusCode.OK);

    private async Task<JsonElement> OwnList(TenantOwner caller) =>
        await Read(await Send(HttpMethod.Get, "reviews", caller: caller), HttpStatusCode.OK);

    private Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, TenantOwner? caller = null) =>
        SendAs(caller ?? _doctor, new HttpRequestMessage(method, $"/api/v1/{path}") { Content = body is null ? null : JsonContent.Create(body) });

    private async Task<HttpResponseMessage> SendAs(TenantOwner caller, HttpRequestMessage request)
    {
        var scope = caller.Role switch
        {
            UserRole.Patient => null,
            UserRole.Doctor => StaffScope.OfDoctor(caller.DoctorId),
            _ => StaffScope.OfClinic(caller.ClinicId),
        };
        var token = _api.Services.GetRequiredService<IAccessTokens>().Issue(caller.UserId, caller.Role, scope).Token;
        request.Headers.Authorization = new("Bearer", token);
        return await _client.SendAsync(request, Cancel);
    }

    private async Task AssertDoctor(int hidden, int used, int sum, int count)
    {
        var doctor = await Doctor();
        Assert.Equal(
            (hidden, used, sum, count),
            (doctor["hiddenReviewCount"].AsInt32, doctor["hideActionsUsed"].AsInt32, doctor["ratingSum"].AsInt32, doctor["ratingCount"].AsInt32));
    }

    private Task SetDoctor(string field, BsonValue value) =>
        _database.GetCollection<BsonDocument>("doctors").UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(_doctor.DoctorId)),
            new BsonDocument("$set", new BsonDocument(field, value)),
            cancellationToken: Cancel);

    private async Task<string> Slug() => (await Doctor())["slug"].AsString;

    private async Task<BsonDocument> Doctor() => (await All("doctors")).Single(doctor => doctor["_id"].ToString() == _doctor.DoctorId);

    private async Task<BsonDocument> Stored(ReviewDocument review) => (await All("reviews")).Single(stored => stored["_id"] == review.Id);

    private async Task<List<BsonDocument>> Audits() =>
        [.. (await All("auditLogs")).Where(entry => entry["actorType"] != "SYSTEM")];

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(new BsonDocument()).ToListAsync(Cancel);
}
