using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain.Auth;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Clinics;

/// <summary>QA-CLINIC-01 without the search, QA-CLINIC-03, and the consent of a clinic, through HTTP and with the real database.</summary>
public sealed class ClinicTests : IAsyncLifetime
{
    private const string Email = "sen@example.com";
    private const string PinCode = "700091";

    private readonly ApiFactory _api;
    private readonly TestWorker _worker;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;

    public ClinicTests(SharedDependencies shared)
    {
        var name = TestWorker.NewName();
        _worker = new TestWorker(shared, name);
        var settings = shared.Settings;
        settings["Mongo:Database"] = name;
        settings["RateLimits:invitation:Requests"] = "1000";
        _api = new ApiFactory(settings);
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        _database = _mongo.GetDatabase(name);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        await _database.GetCollection<BsonDocument>("pinCodes").InsertManyAsync(
            [Area("Sector 1", 22.58, 88.41), Area("Sector 2", 22.60, 88.43), Area("Without location", null, null)], cancellationToken: Cancel);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
        await _worker.DisposeAsync();
        _mongo.Dispose();
    }

    [Fact]
    public async Task Register_SavesAPendingClinicWithItsOwnerAndConsent()
    {
        using var response = await Register(Input(email: "Sen@Example.com", locale: "bn"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/v1/clinic", response.Headers.Location?.AbsolutePath);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal("PENDING", answer.GetProperty("status").GetString());
        Assert.Equal(5, answer.GetProperty("serviceRadiusKm").GetDouble());

        var clinic = Assert.Single(await All("clinics"));
        Assert.Equal(answer.GetProperty("id").GetString(), clinic["_id"].ToString());
        Assert.Equal("PENDING", clinic["status"].AsString);
        Assert.Equal(Email, clinic["email"].AsString);
        var owner = Assert.Single(await All("staffUsers"));
        Assert.Equal("CLINIC_ADMIN", owner["role"].AsString);
        Assert.Equal(clinic["_id"], owner["clinicId"]);
        var consent = Assert.Single(await All("consents"));
        Assert.Equal(owner["_id"], consent["subjectId"]);
        Assert.Equal("STAFF", consent["subjectType"].AsString);
        Assert.Equal("staff_account", consent["purpose"].AsString);
        Assert.Equal("bn", consent["locale"].AsString);
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "CLINIC_REGISTERED" && audit["entityId"] == clinic["_id"]);
    }

    [Fact]
    public async Task Register_SendsTheInvitationToTheOwner()
    {
        await _worker.StartAsync();

        await RegisterClinic();

        await Eventually.IsTrue(async () =>
            (await All("fakeMessages")).Any(message => message["template"] == "staff_invited" && message["to"] == Email));
    }

    [Fact]
    public async Task MapPin_IsStoredWithTheLongitudeFirst()
    {
        await RegisterClinic(lat: 22.59, lng: 88.42);

        var location = Assert.Single(await All("clinics"))["location"];
        Assert.Equal("Point", location["type"].AsString);
        Assert.Equal([88.42, 22.59], location["coordinates"].AsBsonArray.Select(number => number.AsDouble));
    }

    [Theory]
    [InlineData(22.59, "")]
    [InlineData(22.67, "")]
    [InlineData(22.69, "MAP_PIN_FAR")]
    public async Task MapPin_MoreThan10KmFromThePinCentre_GivesAWarning(double lat, string warnings)
    {
        var token = OwnerToken(await RegisterClinic(lat: lat));

        var clinic = await Read(await Send(HttpMethod.Get, "/clinic", token));

        Assert.Equal(warnings, string.Join(',', clinic.GetProperty("warnings").EnumerateArray().Select(warning => warning.GetString())));
        Assert.Equal((lat - 22.59) * 111.2, clinic.GetProperty("pinDistanceKm").GetDouble(), 0.1);
    }

    [Fact]
    public async Task MapPin_WhenThePinCodeIsUnknown_IsAcceptedWithAWarning()
    {
        var clinic = await RegisterClinic(pinCode: "110001");

        Assert.Equal("PIN_CENTRE_UNKNOWN", Assert.Single(clinic.GetProperty("warnings").EnumerateArray()).GetString());
        Assert.Equal(JsonValueKind.Null, clinic.GetProperty("pinDistanceKm").ValueKind);
    }

    [Theory]
    [InlineData("name", " ")]
    [InlineData("name", "a")]
    [InlineData("email", "sen")]
    [InlineData("phone", "9000000001")]
    [InlineData("pinCode", "070009")]
    [InlineData("noticeVersion", "2020-01-01")]
    [InlineData("locale", "ta")]
    [InlineData("name", null)]
    [InlineData("address", null)]
    public async Task Register_WithAWrongOrMissingField_NamesItAndSavesNothing(string field, string? value)
    {
        var input = Input();
        input[field] = value;

        using var response = await Register(input);

        await AssertField(response, field);
        Assert.Empty(await All("clinics"));
    }

    [Fact]
    public async Task Register_WithAPinOutsideIndiaOrASwappedPin_IsRefused()
    {
        using var swapped = await Register(Input(lat: 88.42, lng: 22.59));
        await AssertField(swapped, "location");

        var input = Input();
        input["location"] = new { lat = 22.59 };
        using var half = await Register(input);
        await ApiErrorTests.ReadError(half, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Register_WithAnIncompleteAddress_NamesThePart()
    {
        var input = Input();
        input["address"] = new { line1 = "1 Example Road", city = " ", district = "Kolkata", state = "West Bengal" };

        using var response = await Register(input);

        await AssertField(response, "address.city");
    }

    [Fact]
    public async Task Register_WithAnEmailThatHasAnAccount_IsRefusedAndSavesNothing()
    {
        await RegisterClinic();

        using var response = await Register(Input(email: "SEN@example.com"));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
        Assert.Single(await All("clinics"));
        Assert.Single(await All("consents"));
    }

    [Fact]
    public async Task Update_ChangesOnlyWhatIsSent()
    {
        var before = await RegisterClinic();
        var token = OwnerToken(before);

        var after = await Read(await Send(HttpMethod.Patch, "/clinic", token, new
        {
            phone = "+916000000002",
            serviceRadiusKm = 8.5,
            registrationNumber = " WB-123 ",
            languages = new List<string> { "Bengali", " Hindi ", "Hindi" },
            facilities = new List<string> { "Wheelchair access" },
            openingHours = new[]
            {
                new { weekday = 1, opens = "18:00", closes = "21:00" },
                new { weekday = 1, opens = "09:30", closes = "13:00" },
            },
        }));

        Assert.Equal(after.ToString(), (await Read(await Send(HttpMethod.Get, "/clinic", token))).ToString());
        Assert.Equal("+916000000002", after.GetProperty("phone").GetString());
        Assert.Equal(8.5, after.GetProperty("serviceRadiusKm").GetDouble());
        Assert.Equal("WB-123", after.GetProperty("registrationNumber").GetString());
        Assert.Equal(["Bengali", "Hindi"], after.GetProperty("languages").EnumerateArray().Select(text => text.GetString()));
        Assert.Equal(["09:30", "18:00"], after.GetProperty("openingHours").EnumerateArray().Select(hours => hours.GetProperty("opens").GetString()));
        foreach (var same in new[] { "id", "name", "slug", "email", "address", "location", "pinCode", "status" })
        {
            Assert.Equal(before.GetProperty(same).ToString(), after.GetProperty(same).ToString());
        }

        var audit = Assert.Single(await All("auditLogs"), audit => audit["action"] == "CLINIC_UPDATED");
        Assert.Equal(
            ["phone", "serviceRadiusKm", "registrationNumber", "openingHours", "languages", "facilities"],
            audit["changedFields"].AsBsonArray.Select(name => name.AsString));
    }

    [Fact]
    public async Task Update_WithNothingNew_WritesNothing()
    {
        var clinic = await RegisterClinic();
        var stored = Assert.Single(await All("clinics"));

        await Read(await Send(HttpMethod.Patch, "/clinic", OwnerToken(clinic), new { phone = "+916000000001" }));
        await Read(await Send(HttpMethod.Patch, "/clinic", OwnerToken(clinic), new { }));

        Assert.Equal(stored, Assert.Single(await All("clinics")));
        Assert.DoesNotContain(await All("auditLogs"), audit => audit["action"] == "CLINIC_UPDATED");
    }

    [Theory]
    [InlineData("""{ "serviceRadiusKm": 0.5 }""", "serviceRadiusKm")]
    [InlineData("""{ "serviceRadiusKm": 51 }""", "serviceRadiusKm")]
    [InlineData("""{ "phone": "1" }""", "phone")]
    [InlineData("""{ "location": { "lat": 0, "lng": 0 } }""", "location")]
    [InlineData("""{ "facilities": [null] }""", "facilities")]
    [InlineData("""{ "languages": [" "] }""", "languages")]
    [InlineData("""{ "openingHours": [null] }""", "openingHours")]
    [InlineData("""{ "openingHours": [{ "weekday": 0, "opens": "09:00", "closes": "10:00" }] }""", "openingHours")]
    [InlineData("""{ "openingHours": [{ "weekday": 1, "opens": "24:00", "closes": "25:00" }] }""", "openingHours")]
    [InlineData("""{ "openingHours": [{ "weekday": 1, "opens": "21:00", "closes": "09:00" }] }""", "openingHours")]
    [InlineData("""{ "openingHours": [{ "weekday": 1, "opens": "09:00", "closes": "12:00" }, { "weekday": 1, "opens": "11:00", "closes": "13:00" }] }""", "openingHours")]
    public async Task Update_WithAWrongField_NamesItAndSavesNothing(string json, string field)
    {
        var token = OwnerToken(await RegisterClinic());
        var stored = Assert.Single(await All("clinics"));

        using var response = await Send(HttpMethod.Patch, "/clinic", token, JsonSerializer.Deserialize<JsonElement>(json));

        await AssertField(response, field);
        Assert.Equal(stored, Assert.Single(await All("clinics")));
    }

    [Fact]
    public async Task Update_OfNamePinCodeOrCityAfterTheApproval_IsRefused()
    {
        var clinic = await RegisterClinic();
        await SetStatus("ACTIVE");

        using var name = await Send(HttpMethod.Patch, "/clinic", OwnerToken(clinic), new { name = "Roy Clinic" });
        using var pinCode = await Send(HttpMethod.Patch, "/clinic", OwnerToken(clinic), new { pinCode = "700092" });
        using var location = await Send(HttpMethod.Patch, "/clinic", OwnerToken(clinic), new { location = new { lat = 28.61, lng = 77.2 } });
        var radius = await Read(await Send(HttpMethod.Patch, "/clinic", OwnerToken(clinic), new { name = "Sen Clinic", serviceRadiusKm = 9 }));

        await ApiErrorTests.ReadError(name, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(pinCode, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(location, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal("ACTIVE", radius.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Resubmit_AfterTheClinicCorrectedARejection_IsPendingAgain()
    {
        var token = OwnerToken(await RegisterClinic(lat: 22.72));
        await SetStatus("REJECTED", "Map location does not match PIN");
        var rejected = await Read(await Send(HttpMethod.Get, "/clinic", token));
        Assert.Equal("Map location does not match PIN", rejected.GetProperty("statusReason").GetString());

        var corrected = await Read(await Send(HttpMethod.Patch, "/clinic", token, new { location = new { lat = 22.59, lng = 88.42 } }));
        Assert.Equal("REJECTED", corrected.GetProperty("status").GetString());
        var sent = await Read(await Send(HttpMethod.Post, "/clinic/resubmit", token));

        Assert.Equal("PENDING", sent.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, sent.GetProperty("statusReason").ValueKind);
        Assert.Empty(sent.GetProperty("warnings").EnumerateArray());
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "CLINIC_RESUBMITTED");
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("ACTIVE")]
    [InlineData("SUSPENDED")]
    [InlineData("CLOSED")]
    public async Task Resubmit_OfAClinicThatIsNotRejected_IsRefused(string status)
    {
        var token = OwnerToken(await RegisterClinic());
        await SetStatus(status);

        using var response = await Send(HttpMethod.Post, "/clinic/resubmit", token);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal(status, Assert.Single(await All("clinics"))["status"].AsString);
    }

    [Fact]
    public async Task FrontDesk_SeesTheClinicButCannotChangeIt()
    {
        var clinic = await RegisterClinic();
        var token = Token(UserRole.FrontDesk, "65f0c0ffee65f0c0ffee65f3", clinic);

        await Read(await Send(HttpMethod.Get, "/clinic", token));

        using var update = await Send(HttpMethod.Patch, "/clinic", token, new { serviceRadiusKm = 9 });
        using var resubmit = await Send(HttpMethod.Post, "/clinic/resubmit", token);
        using var invite = await Send(HttpMethod.Post, "/clinic/staff", token, new { email = "desk@example.com" });
        await ApiErrorTests.ReadError(update, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(resubmit, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(invite, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task WithoutALogin_TheOwnClinicIsClosed()
    {
        using var get = await Send(HttpMethod.Get, "/clinic", token: null);
        using var update = await Send(HttpMethod.Patch, "/clinic", token: null, new { });

        await ApiErrorTests.ReadError(get, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await ApiErrorTests.ReadError(update, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task InviteFrontDesk_CreatesAnAccountOfThisClinicOnly()
    {
        var clinic = await RegisterClinic();
        await SetStatus("ACTIVE");

        using var response = await Send(HttpMethod.Post, "/clinic/staff", OwnerToken(clinic), new { email = "Desk@example.com" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var desk = Assert.Single(await All("staffUsers"), user => user["email"] == "desk@example.com");
        Assert.Equal("FRONT_DESK", desk["role"].AsString);
        Assert.Equal(clinic.GetProperty("id").GetString(), desk["clinicId"].ToString());
        Assert.Equal(2, (await All("outbox")).Count(record => record["type"] == "STAFF_INVITED"));
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("REJECTED")]
    [InlineData("SUSPENDED")]
    public async Task InviteFrontDesk_BeforeTheApproval_IsRefusedAndBlocksNobody(string status)
    {
        var token = OwnerToken(await RegisterClinic());
        await SetStatus(status);

        using var response = await Send(HttpMethod.Post, "/clinic/staff", token, new { email = "roy@example.com" });

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await RegisterClinic(email: "roy@example.com");
    }

    [Fact]
    public async Task InviteFrontDesk_WithTheEmailOfAnotherAccount_IsRefused()
    {
        var clinic = await RegisterClinic();
        await RegisterClinic(email: "roy@example.com");
        await SetStatus("ACTIVE");

        using var response = await Send(HttpMethod.Post, "/clinic/staff", OwnerToken(clinic), new { email = "roy@example.com" });

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
    }

    [Fact]
    public async Task InviteFrontDesk_ManyTimes_StopsAfterThree()
    {
        var token = OwnerToken(await RegisterClinic());
        await SetStatus("ACTIVE");
        for (var i = 0; i < 3; i++)
        {
            using var sent = await Send(HttpMethod.Post, "/clinic/staff", token, new { email = "desk@example.com" });
            Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        }

        using var response = await Send(HttpMethod.Post, "/clinic/staff", token, new { email = "desk@example.com" });

        await ApiErrorTests.ReadError(response, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
    }

    [Fact]
    public async Task WithdrawStaffAccount_EndsTheListingAndTheClinicCannotBeChanged()
    {
        var token = OwnerToken(await RegisterClinic(), await OwnerId());
        await SetStatus("ACTIVE");

        var answer = await Read(await Consent(token, granted: false));

        Assert.False(answer.GetProperty("granted").GetBoolean());
        Assert.Equal("CLOSED", Assert.Single(await All("clinics"))["status"].AsString);
        Assert.True(Assert.Single(await All("consents"))["withdrawnAt"].IsValidDateTime);
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "CLINIC_CLOSED");
        using var update = await Send(HttpMethod.Patch, "/clinic", token, new { serviceRadiusKm = 9 });
        using var invite = await Send(HttpMethod.Post, "/clinic/staff", token, new { email = "desk@example.com" });
        await ApiErrorTests.ReadError(update, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(invite, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
    }

    [Fact]
    public async Task GrantStaffAccountAgain_NeedsANewApproval()
    {
        var token = OwnerToken(await RegisterClinic(), await OwnerId());
        await SetStatus("SUSPENDED", "Wrong address");
        await Read(await Consent(token, granted: false));

        var answer = await Read(await Consent(token, granted: true));

        Assert.True(answer.GetProperty("granted").GetBoolean());
        var clinic = Assert.Single(await All("clinics"));
        Assert.Equal("PENDING", clinic["status"].AsString);
        Assert.Equal("Wrong address", clinic["statusReason"].AsString);
        Assert.Equal(2, (await All("consents")).Count);
    }

    [Fact]
    public async Task GrantStaffAccount_InAnotherLanguage_DoesNotChangeAnActiveClinic()
    {
        var token = OwnerToken(await RegisterClinic(), await OwnerId());
        await SetStatus("ACTIVE");

        await Read(await Consent(token, granted: true));
        await Read(await Consent(token, granted: true, locale: "hi"));

        Assert.Equal("ACTIVE", Assert.Single(await All("clinics"))["status"].AsString);
        Assert.Equal(2, (await All("consents")).Count);
    }

    [Fact]
    public async Task WithdrawAndGrantAtOnce_NeverListAClinicWithoutConsent()
    {
        var token = OwnerToken(await RegisterClinic(), await OwnerId());
        for (var i = 0; i < 10; i++)
        {
            var answers = await Task.WhenAll(
                Consent(token, granted: false), Consent(token, granted: true, locale: "hi"), Consent(token, granted: false), Consent(token, granted: true));

            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
            var hasConsent = (await All("consents")).Any(consent => !consent.TryGetValue("withdrawnAt", out var at) || at.IsBsonNull);
            Assert.Equal(hasConsent ? "PENDING" : "CLOSED", Assert.Single(await All("clinics"))["status"].AsString);
        }
    }

    [Theory]
    [InlineData(UserRole.FrontDesk, HttpStatusCode.Forbidden, "FORBIDDEN")]
    [InlineData(UserRole.Doctor, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE")]
    public async Task StaffAccount_OfSomeoneWithoutAClinicOfTheirOwn_IsRefusedAndTheClinicStays(UserRole role, HttpStatusCode status, string code)
    {
        var clinic = await RegisterClinic();
        var id = await OwnerId();
        await _database.GetCollection<BsonDocument>("staffUsers").UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(id)),
            Builders<BsonDocument>.Update.Set("role", JsonNamingPolicy.SnakeCaseUpper.ConvertName(role.ToString())),
            cancellationToken: Cancel);
        var token = Token(role, id, clinic);

        using var withdrawal = await Consent(token, granted: false);
        using var grant = await Consent(token, granted: true);

        await ApiErrorTests.ReadError(withdrawal, status, code);
        await ApiErrorTests.ReadError(grant, status, code);
        Assert.Equal("PENDING", Assert.Single(await All("clinics"))["status"].AsString);
    }

    [Fact]
    public async Task Indexes_ServeTheSearchAndKeepAddressesUnique()
    {
        await RegisterClinic();

        using var cursor = await _database.GetCollection<BsonDocument>("clinics").Indexes.ListAsync(Cancel);
        var indexes = await cursor.ToListAsync(Cancel);

        Assert.Contains(indexes, index => index["key"] == new BsonDocument("location", "2dsphere"));
        Assert.Contains(indexes, index => index["key"] == new BsonDocument { ["status"] = 1, ["pinCode"] = 1 });
        Assert.Contains(indexes, index => index["key"] == new BsonDocument("slug", 1) && index["unique"].AsBoolean);
    }

    private static BsonDocument Area(string name, double? lat, double? lng) => new()
    {
        ["pinCode"] = PinCode,
        ["area"] = name,
        ["district"] = "Kolkata",
        ["state"] = "West Bengal",
        ["location"] = lat is null
            ? BsonNull.Value
            : new BsonDocument { ["type"] = "Point", ["coordinates"] = new BsonArray { lng!.Value, lat.Value } },
        ["createdAt"] = DateTime.UtcNow,
        ["updatedAt"] = DateTime.UtcNow,
    };

    private static Dictionary<string, object?> Input(
        string email = Email, double lat = 22.59, double lng = 88.42, string pinCode = PinCode, string locale = "en") => new()
        {
            ["name"] = "Sen Clinic",
            ["email"] = email,
            ["phone"] = "+916000000001",
            ["address"] = new { line1 = "1 Example Road", city = "Kolkata", district = "Kolkata", state = "West Bengal" },
            ["pinCode"] = pinCode,
            ["location"] = new { lat, lng },
            ["noticeVersion"] = ConsentNotices.CurrentVersion,
            ["locale"] = locale,
        };

    private static async Task AssertField(HttpResponseMessage response, string field)
    {
        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal([field], error.GetProperty("fields").EnumerateObject().Select(property => property.Name));
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        }
    }

    private Task<HttpResponseMessage> Register(Dictionary<string, object?> input) => Send(HttpMethod.Post, "/clinics", token: null, input);

    private async Task<JsonElement> RegisterClinic(string email = Email, double lat = 22.59, double lng = 88.42, string pinCode = PinCode)
    {
        using var response = await Register(Input(email, lat, lng, pinCode));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private Task<HttpResponseMessage> Consent(string token, bool granted, string locale = "en") =>
        Send(HttpMethod.Put, "/me/consents/staff_account", token, new { granted, noticeVersion = ConsentNotices.CurrentVersion, locale });

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1{path}");
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        request.Content = body is null ? null : JsonContent.Create(body);
        return await _client.SendAsync(request, Cancel);
    }

    // ClinicDecisionTests has the decisions of an admin.
    private Task SetStatus(string status, string? reason = null) => _database.GetCollection<BsonDocument>("clinics").UpdateManyAsync(
        FilterDefinition<BsonDocument>.Empty,
        Builders<BsonDocument>.Update.Set("status", status).Set("statusReason", reason),
        cancellationToken: Cancel);

    private async Task<string> OwnerId() => Assert.Single(await All("staffUsers"))["_id"].ToString()!;

    private string OwnerToken(JsonElement clinic, string userId = "65f0c0ffee65f0c0ffee65f2") => Token(UserRole.ClinicAdmin, userId, clinic);

    private string Token(UserRole role, string userId, JsonElement clinic) => _api.Services.GetRequiredService<IAccessTokens>()
        .Issue(userId, role, StaffScope.OfClinic(clinic.GetProperty("id").GetString()!)).Token;

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);
}
