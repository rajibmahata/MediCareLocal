using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.IntegrationTests.Doctors;

/// <summary>QA-DOC-02, QA-DOC-04 and the consent of a doctor, through HTTP and with the real database.</summary>
public sealed class DoctorTests : IAsyncLifetime
{
    private const string Email = "asha@example.com";
    private const string Phone = "+916000000011";
    private const string Private = "Private bio";

    private static readonly string[] Education = ["MBBS, Kolkata"];
    private static readonly string[] Languages = ["Bengali", "English"];

    private readonly ApiFactory _api;
    private readonly TestWorker _worker;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;
    private string _category = null!;
    private Clinic _first = null!;
    private Clinic _second = null!;

    public DoctorTests(SharedDependencies shared)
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
        _category = (await All("categories")).First(category => category["active"].AsBoolean)["_id"].ToString()!;
        _first = await SaveClinic("First Clinic");
        _second = await SaveClinic("Second Clinic");
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
        await _worker.DisposeAsync();
        _mongo.Dispose();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("--")]
    [InlineData("missing")]
    public async Task Add_WithoutARegistrationNumber_IsRefusedAndSavesNothing(string? number)
    {
        var input = Input(number: number);
        if (number == "missing")
        {
            input.Remove("registrationNumber");
        }

        using var response = await Add(_first, input);

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "REGISTRATION_NUMBER_REQUIRED");
        Assert.True(error.GetProperty("fields").TryGetProperty("registrationNumber", out _));
        Assert.Empty(await All("doctors"));
        Assert.Empty(await All("staffUsers"));
    }

    [Theory]
    [InlineData("registrationNumber", null)]
    [InlineData("registrationNumber", " ")]
    [InlineData("registrationKey", null)]
    public async Task Database_RefusesADoctorWithoutARegistrationNumber(string field, string? value)
    {
        var doctor = new BsonDocument
        {
            ["slug"] = "dr-sen",
            ["registrationNumber"] = "1",
            ["registrationCouncil"] = "WBMC",
            ["registrationKey"] = "WBMC:1",
        };
        doctor[field] = value is null ? BsonNull.Value : value;

        await Assert.ThrowsAsync<MongoWriteException>(() =>
            _database.GetCollection<BsonDocument>("doctors").InsertOneAsync(doctor, cancellationToken: Cancel));
    }

    [Fact]
    public async Task Add_SavesAPendingDoctorWithALinkAndAnInvitation()
    {
        await _worker.StartAsync();

        using var response = await Add(_first, Input());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal("PENDING", answer.GetProperty("verificationStatus").GetString());
        Assert.Equal("wb 12345", answer.GetProperty("registrationNumber").GetString());
        var doctor = Assert.Single(await All("doctors"));
        Assert.Equal(answer.GetProperty("id").GetString(), doctor["_id"].ToString());
        Assert.Equal("WBMC:WB12345", doctor["registrationKey"].AsString);
        Assert.Equal(ObjectId.Parse(_category), doctor["categoryId"].AsObjectId);
        Assert.False(doctor["contactPublic"].AsBoolean);
        var link = Assert.Single(await All("affiliations"));
        Assert.Equal("ACTIVE", link["status"].AsString);
        Assert.Equal(_first.Id, link["clinicId"].ToString());
        Assert.Equal(doctor["_id"], link["doctorId"]);
        Assert.Equal(_first.AdminId, link["requestedBy"].ToString());
        var login = Assert.Single(await All("staffUsers"));
        Assert.Equal("DOCTOR", login["role"].AsString);
        Assert.Equal(doctor["_id"], login["doctorId"]);
        Assert.Empty(await All("consents"));
        await Eventually.IsTrue(async () =>
            (await All("fakeMessages")).Any(message => message["template"] == "staff_invited" && message["to"] == Email));
    }

    [Theory]
    [InlineData("name", "a")]
    [InlineData("name", null)]
    [InlineData("email", "asha")]
    [InlineData("qualification", " ")]
    [InlineData("registrationCouncil", " ")]
    [InlineData("experienceYears", 71)]
    [InlineData("experienceYears", -1)]
    [InlineData("contactNumber", "6000000011")]
    [InlineData("categoryId", "65f0c0ffee65f0c0ffee6500")]
    [InlineData("categoryId", "none")]
    public async Task Add_WithAWrongField_NamesItAndSavesNothing(string field, object? value)
    {
        var input = Input();
        input[field] = value;

        using var response = await Add(_first, input);

        await AssertField(response, field);
        Assert.Empty(await All("doctors"));
        Assert.Empty(await All("staffUsers"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Add_WithACategoryThatIsHidden_IsRefused(bool onlyTheParent)
    {
        var parent = await SaveCategory(active: false, parentId: null);
        var category = onlyTheParent ? await SaveCategory(active: true, parent) : parent;

        using var response = await Add(_first, Input(category: category));

        await AssertField(response, "categoryId");
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("SUSPENDED")]
    [InlineData("CLOSED")]
    public async Task Add_ByAClinicThatIsNotApproved_IsRefusedAndWritesToNobody(string status)
    {
        await Set("clinics", _first.Id, "status", status);

        using var response = await Add(_first, Input());

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Empty(await All("staffUsers"));
        Assert.Empty(await All("outbox"));
    }

    [Fact]
    public async Task Add_WithTheEmailOfAnotherDoctor_IsRefused()
    {
        await AddNew(_first, Input());

        using var response = await Add(_first, Input(number: "999"));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
        Assert.Single(await All("doctors"));
    }

    [Fact]
    public async Task Add_ManyDoctorsToOneEmail_StopsAfterThree()
    {
        for (var i = 0; i < 3; i++)
        {
            using var sent = await Add(_first, Input());
            Assert.True(sent.IsSuccessStatusCode);
        }

        using var response = await Add(_first, Input());

        await ApiErrorTests.ReadError(response, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
    }

    [Fact]
    public async Task Add_OfAKnownRegistration_AsksTheDoctorAndTellsTheClinicNothing()
    {
        await _worker.StartAsync();
        var doctor = await AddNew(_first, Input());
        await Open(doctor);
        using var update = await Send(HttpMethod.Patch, "/doctor", doctor.Token, new { bio = Private });

        using var response = await Add(_second, Input(name: "Someone Else", email: "other@example.com", number: "WB-12345", council: "w.b.m.c."));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync(Cancel));
        Assert.Empty((await Read(await Send(HttpMethod.Get, "/clinic/doctors", _second.Token))).EnumerateArray());
        Assert.Equal("Dr Asha Sen", Assert.Single(await All("doctors"))["name"].AsString);
        Assert.Single(await All("staffUsers"));
        Assert.Single(await All("affiliations"), link => link["status"] == "REQUESTED" && link["clinicId"] == ObjectId.Parse(_second.Id));
        await Eventually.IsTrue(async () =>
            (await All("fakeMessages")).Count(message => message["template"] == "affiliation_requested") == 2);
        var messages = (await All("fakeMessages")).Where(message => message["template"] == "affiliation_requested").ToList();
        Assert.Equal([Phone, Email], messages.Select(message => message["to"].AsString).Order(StringComparer.Ordinal));
        Assert.All(messages, message => Assert.Contains("Second Clinic", message["text"].AsString, StringComparison.Ordinal));
        Assert.DoesNotContain(await All("fakeMessages"), message => message["to"] == "other@example.com");
    }

    [Fact]
    public async Task Add_OfAKnownRegistrationTwice_SendsOneRequest()
    {
        await AddNew(_first, Input());

        using var once = await Add(_second, Input());
        using var twice = await Add(_second, Input());

        Assert.Equal(HttpStatusCode.Accepted, twice.StatusCode);
        Assert.Equal(2, (await All("affiliations")).Count);
        Assert.Single(await All("outbox"), record => record["type"] == "AFFILIATION_REQUESTED");
    }

    [Fact]
    public async Task Add_OfOneRegistrationByTwoClinicsAtOnce_CreatesOneDoctor()
    {
        for (var i = 0; i < 5; i++)
        {
            var number = $"77{i}";
            var answers = await Task.WhenAll(
                Add(_first, Input(email: $"a{i}@example.com", number: number)), Add(_second, Input(email: $"b{i}@example.com", number: number)));

            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Accepted], answers.Select(answer => answer.StatusCode).Order());
            Assert.Single(await All("doctors"), doctor => doctor["registrationNumber"] == number);
        }

        Assert.Equal(5, (await All("affiliations")).Count(link => link["status"] == "ACTIVE"));
        Assert.Equal(5, (await All("affiliations")).Count(link => link["status"] == "REQUESTED"));
        Assert.Equal(5, (await All("staffUsers")).Count);
    }

    [Fact]
    public async Task Add_AgainBeforeTheFirstLogin_SendsANewInvitationToTheCorrectedEmail()
    {
        await AddNew(_first, Input(email: "wrong@example.com"));

        using var response = await Add(_first, Input());

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(Email, Assert.Single(await All("staffUsers"))["email"].AsString);
        Assert.Equal(2, (await All("staffLinks")).Count);
        Assert.Single(await All("staffLinks"), link => !link.TryGetValue("usedAt", out var at) || at.IsBsonNull);
        Assert.Equal(2, (await All("outbox")).Count(record => record["type"] == "STAFF_INVITED"));
    }

    [Fact]
    public async Task Add_AgainByAnotherClinic_NeverChangesTheEmail()
    {
        await AddNew(_first, Input());

        using var response = await Add(_second, Input(email: "thief@example.com"));

        Assert.Equal(Email, Assert.Single(await All("staffUsers"))["email"].AsString);
    }

    [Fact]
    public async Task Add_OfADoctorWhoWorksHereAndHasLoggedIn_IsRefused()
    {
        var doctor = await AddNew(_first, Input());
        await Open(doctor);

        using var response = await Add(_first, Input(email: "thief@example.com"));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
        Assert.Equal(Email, Assert.Single(await All("staffUsers"))["email"].AsString);
    }

    [Fact]
    public async Task Doctor_SeesOnlyLinkedClinics_AndEndingOneLinkKeepsTheOther()
    {
        var doctor = await AddNew(_first, Input());
        await SaveClinic("Third Clinic");
        using var asked = await Add(_second, Input());
        var links = (await Links(doctor)).ToDictionary(link => link.GetProperty("clinicName").GetString()!);
        Assert.Equal(["First Clinic", "Second Clinic"], links.Keys);
        Assert.Equal("ACTIVE", links["First Clinic"].GetProperty("status").GetString());
        Assert.Equal("REQUESTED", links["Second Clinic"].GetProperty("status").GetString());

        var accepted = await Read(await Decide(doctor, links["Second Clinic"], accept: true));

        Assert.Equal("ACTIVE", accepted.GetProperty("status").GetString());
        Assert.Single((await Read(await Send(HttpMethod.Get, "/clinic/doctors", _second.Token))).EnumerateArray());

        var ended = await Read(await Decide(doctor, links["First Clinic"], accept: false));

        Assert.Equal("ENDED", ended.GetProperty("status").GetString());
        Assert.Equal("Second Clinic", Assert.Single(await Links(doctor)).GetProperty("clinicName").GetString());
        Assert.Empty((await Read(await Send(HttpMethod.Get, "/clinic/doctors", _first.Token))).EnumerateArray());
        Assert.Single((await Read(await Send(HttpMethod.Get, "/clinic/doctors", _second.Token))).EnumerateArray());
        using var again = await Decide(doctor, links["First Clinic"], accept: true);
        await ApiErrorTests.ReadError(again, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
    }

    [Fact]
    public async Task Refuse_EndsTheRequest_AndTheClinicCanAskAgain()
    {
        var doctor = await AddNew(_first, Input());
        using var asked = await Add(_second, Input());
        var request = (await Links(doctor))[1];

        await Read(await Decide(doctor, request, accept: false));
        await Read(await Decide(doctor, request, accept: false));
        Assert.Single(await Links(doctor));
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "AFFILIATION_ENDED");

        using var askedAgain = await Add(_second, Input());

        Assert.Equal(HttpStatusCode.Accepted, askedAgain.StatusCode);
        Assert.Equal("REQUESTED", (await Links(doctor))[1].GetProperty("status").GetString());
        Assert.Equal(2, (await All("affiliations")).Count);
    }

    [Fact]
    public async Task Decide_WithoutAnAnswer_ChangesNothing()
    {
        var doctor = await AddNew(_first, Input());
        var link = Assert.Single(await Links(doctor));

        using var response = await Send(HttpMethod.Post, $"/doctor/affiliations/{link.GetProperty("id").GetString()}/decision", doctor.Token, new { });

        Assert.False(response.IsSuccessStatusCode);
        Assert.Single(await Links(doctor));
    }

    [Fact]
    public async Task Update_ChangesOnlyWhatIsSent()
    {
        var doctor = await AddNew(_first, Input());

        await Read(await Send(HttpMethod.Patch, "/doctor", doctor.Token, new
        {
            contactPublic = true,
            consultationFee = 500,
            bio = " Two lines\nof text ",
            education = Education,
            links = new[] { new { label = " Site ", url = "https://example.com/asha" } },
            languages = Languages,
        }));
        var answer = await Read(await Send(HttpMethod.Patch, "/doctor", doctor.Token, new { experienceYears = 9 }));

        Assert.Equal(9, answer.GetProperty("experienceYears").GetInt32());
        Assert.Equal(500, answer.GetProperty("consultationFee").GetInt32());
        Assert.Equal(Phone, answer.GetProperty("contactNumber").GetString());
        Assert.True(answer.GetProperty("contactPublic").GetBoolean());
        Assert.Equal("Two lines\nof text", answer.GetProperty("bio").GetString());
        Assert.Equal("Site", answer.GetProperty("links")[0].GetProperty("label").GetString());
        Assert.Equal("Dr Asha Sen", answer.GetProperty("name").GetString());
        var removed = await Read(await Send(HttpMethod.Patch, "/doctor", doctor.Token, new { contactNumber = "", bio = "" }));
        Assert.Equal(JsonValueKind.Null, removed.GetProperty("contactNumber").ValueKind);
        Assert.Equal(JsonValueKind.Null, removed.GetProperty("bio").ValueKind);
        var audits = (await All("auditLogs")).Where(audit => audit["action"] == "DOCTOR_UPDATED").ToList();
        Assert.Equal(["experienceYears"], audits[1]["changedFields"].AsBsonArray.Select(field => field.AsString));
    }

    [Theory]
    [InlineData("""{"contactNumber":"123"}""", "contactNumber")]
    [InlineData("""{"consultationFee":-1}""", "consultationFee")]
    [InlineData("""{"experienceYears":71}""", "experienceYears")]
    [InlineData("""{"education":[" "]}""", "education")]
    [InlineData("""{"links":[{"label":"Site","url":"http://example.com"}]}""", "links")]
    [InlineData("""{"links":[{"label":"Site","url":"javascript:alert(1)"}]}""", "links")]
    [InlineData("""{"links":[{"label":"Site","url":"https://bank.example@example.com"}]}""", "links")]
    [InlineData("""{"links":[null]}""", "links")]
    public async Task Update_WithAWrongField_NamesItAndSavesNothing(string json, string field)
    {
        var doctor = await AddNew(_first, Input());

        using var response = await Send(HttpMethod.Patch, "/doctor", doctor.Token, JsonDocument.Parse(json).RootElement);

        await AssertField(response, field);
        Assert.DoesNotContain(await All("auditLogs"), audit => audit["action"] == "DOCTOR_UPDATED");
    }

    [Fact]
    public async Task ClinicStaff_NeverSeeTheContactNumber_AndTheFrontDeskCannotAddADoctor()
    {
        await AddNew(_first, Input());
        var desk = Token(UserRole.FrontDesk, EntityId.New(), StaffScope.OfClinic(_first.Id));

        using var list = await Send(HttpMethod.Get, "/clinic/doctors", desk);
        using var add = await Send(HttpMethod.Post, "/clinic/doctors", desk, Input(number: "999", email: "new@example.com"));

        var text = await list.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("Dr Asha Sen", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Phone, text, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, add.StatusCode);
    }

    [Fact]
    public async Task StaffAccount_WhenWithdrawn_EndsTheListing_AndGivingItAgainNeedsANewCheck()
    {
        var doctor = await AddNew(_first, Input());
        using var never = await Consent(doctor, granted: false);
        Assert.Equal(HttpStatusCode.NotFound, never.StatusCode);
        await Read(await Consent(doctor, granted: true));
        await Set("doctors", doctor.Id, "verificationStatus", "VERIFIED");

        await Read(await Consent(doctor, granted: false));

        Assert.Equal("CLOSED", Assert.Single(await All("doctors"))["verificationStatus"].AsString);
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "DOCTOR_CLOSED");
        using var update = await Send(HttpMethod.Patch, "/doctor", doctor.Token, new { consultationFee = 1 });
        await ApiErrorTests.ReadError(update, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        using var asked = await Add(_second, Input());
        var request = (await Links(doctor))[1];
        using var join = await Decide(doctor, request, accept: true);
        await ApiErrorTests.ReadError(join, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await Read(await Decide(doctor, request, accept: false));

        await Read(await Consent(doctor, granted: true));

        Assert.Equal("PENDING", Assert.Single(await All("doctors"))["verificationStatus"].AsString);
        Assert.Equal("ACTIVE", Assert.Single(await All("clinics"), clinic => clinic["name"] == "First Clinic")["status"].AsString);
    }

    [Fact]
    public async Task StaffAccount_WithdrawnAndGivenAtOnce_NeverListsADoctorWithoutConsent()
    {
        var doctor = await AddNew(_first, Input());
        await Read(await Consent(doctor, granted: true));
        for (var i = 0; i < 5; i++)
        {
            var answers = await Task.WhenAll(
                Consent(doctor, granted: false), Consent(doctor, granted: true, "hi"), Consent(doctor, granted: false), Consent(doctor, granted: true));

            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
            var hasConsent = (await All("consents")).Any(consent => !consent.TryGetValue("withdrawnAt", out var at) || at.IsBsonNull);
            Assert.Equal(hasConsent ? "PENDING" : "CLOSED", Assert.Single(await All("doctors"))["verificationStatus"].AsString);
        }
    }

    [Theory]
    [InlineData("status", "ENDED", "REQUEST_ANSWERED")]
    [InlineData("verificationStatus", "CLOSED", "ACCOUNT_CLOSED")]
    public async Task RequestMessage_WhenItIsTooLate_IsNotSent(string field, string value, string reason)
    {
        var doctor = await AddNew(_first, Input());
        using var asked = await Add(_second, Input());
        if (field == "status")
        {
            await Read(await Decide(doctor, (await Links(doctor))[1], accept: false));
        }
        else
        {
            await Set("doctors", doctor.Id, field, value);
        }

        await _worker.StartAsync();

        await Eventually.IsTrue(async () => (await All("notifications")).Count(sent => sent["status"] == "SKIPPED" && sent["skipReason"] == reason) == 2);
        Assert.DoesNotContain(await All("fakeMessages"), message => message["template"] == "affiliation_requested");
    }

    [Fact]
    public async Task Indexes_KeepRegistrationsAndLinksUnique()
    {
        Assert.Contains(await Indexes("doctors"), index => index["key"] == new BsonDocument("registrationKey", 1) && index["unique"].AsBoolean);
        Assert.Contains(await Indexes("doctors"), index => index["key"] == new BsonDocument("slug", 1) && index["unique"].AsBoolean);
        Assert.Contains(
            await Indexes("doctors"),
            index => index["key"] == new BsonDocument { ["categoryId"] = 1, ["verificationStatus"] = 1, ["rankScore"] = -1 });
        Assert.Contains(
            await Indexes("affiliations"),
            index => index["key"] == new BsonDocument { ["clinicId"] = 1, ["doctorId"] = 1 } && index["unique"].AsBoolean);
        Assert.Contains(await Indexes("affiliations"), index => index["key"] == new BsonDocument { ["doctorId"] = 1, ["status"] = 1 });
        Assert.Contains(await Indexes("staffUsers"), index => index["key"] == new BsonDocument("doctorId", 1));
    }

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

    private Dictionary<string, object?> Input(
        string name = "Dr Asha Sen", string email = Email, string? number = "wb 12345", string council = "WBMC", string? category = null) => new()
        {
            ["name"] = name,
            ["email"] = email,
            ["categoryId"] = category ?? _category,
            ["qualification"] = "MBBS",
            ["experienceYears"] = 5,
            ["registrationNumber"] = number,
            ["registrationCouncil"] = council,
            ["contactNumber"] = Phone,
        };

    private Task<HttpResponseMessage> Add(Clinic clinic, Dictionary<string, object?> input) =>
        Send(HttpMethod.Post, "/clinic/doctors", clinic.Token, input);

    private async Task<Login> AddNew(Clinic clinic, Dictionary<string, object?> input)
    {
        using var response = await Add(clinic, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetString()!;
        var userId = Assert.Single(await All("staffUsers"), user => user["doctorId"] == ObjectId.Parse(id))["_id"].ToString()!;
        return new Login(id, userId, Token(UserRole.Doctor, userId, StaffScope.OfDoctor(id)));
    }

    /// <summary>As if the doctor had used the link of the invitation.</summary>
    private Task Open(Login doctor) => Set("staffUsers", doctor.UserId, "passwordHash", "a hash");

    private async Task<JsonElement[]> Links(Login doctor) =>
        [.. (await Read(await Send(HttpMethod.Get, "/doctor/affiliations", doctor.Token))).EnumerateArray()];

    private Task<HttpResponseMessage> Decide(Login doctor, JsonElement link, bool accept) =>
        Send(HttpMethod.Post, $"/doctor/affiliations/{link.GetProperty("id").GetString()}/decision", doctor.Token, new { accept });

    private Task<HttpResponseMessage> Consent(Login doctor, bool granted, string locale = "en") =>
        Send(HttpMethod.Put, "/me/consents/staff_account", doctor.Token, new { granted, noticeVersion = ConsentNotices.CurrentVersion, locale });

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = body is null ? null : JsonContent.Create(body);
        return await _client.SendAsync(request, Cancel);
    }

    private string Token(UserRole role, string userId, StaffScope scope) =>
        _api.Services.GetRequiredService<IAccessTokens>().Issue(userId, role, scope).Token;

    private async Task<Clinic> SaveClinic(string name)
    {
        var id = EntityId.New();
        await _database.GetCollection<ClinicDocument>(ClinicDocument.Collection).InsertOneAsync(
            new ClinicDocument
            {
                Id = ObjectId.Parse(id),
                Name = name,
                Slug = name,
                Email = $"{id}@example.com",
                Phone = "+916000000001",
                Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
                PinCode = "700091",
                Location = GeoJson.Point(GeoJson.Geographic(88.41, 22.58)),
                ServiceRadiusKm = 5,
                OpeningHours = [],
                Languages = [],
                Facilities = [],
                Status = ClinicStatus.Active,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        var adminId = EntityId.New();
        return new Clinic(id, adminId, Token(UserRole.ClinicAdmin, adminId, StaffScope.OfClinic(id)));
    }

    private async Task<string> SaveCategory(bool active, string? parentId)
    {
        var category = new BsonDocument
        {
            ["_id"] = ObjectId.GenerateNewId(),
            ["name"] = new BsonDocument("en", "Category"),
            ["description"] = new BsonDocument("en", "About"),
            ["parentId"] = parentId is null ? BsonNull.Value : ObjectId.Parse(parentId),
            ["active"] = active,
            ["sortOrder"] = 1,
            ["createdAt"] = DateTime.UtcNow,
            ["updatedAt"] = DateTime.UtcNow,
        };
        await _database.GetCollection<BsonDocument>("categories").InsertOneAsync(category, cancellationToken: Cancel);
        return category["_id"].ToString()!;
    }

    private Task Set(string collection, string id, string field, string value) => _database.GetCollection<BsonDocument>(collection)
        .UpdateOneAsync(new BsonDocument("_id", ObjectId.Parse(id)), Builders<BsonDocument>.Update.Set(field, value), cancellationToken: Cancel);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);

    private async Task<List<BsonDocument>> Indexes(string collection)
    {
        using var cursor = await _database.GetCollection<BsonDocument>(collection).Indexes.ListAsync(Cancel);
        return await cursor.ToListAsync(Cancel);
    }

    private sealed record Clinic(string Id, string AdminId, string Token);

    private sealed record Login(string Id, string UserId, string Token);
}
