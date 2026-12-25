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

/// <summary>QA-CLINIC-02: what admins decide about clinics, and the messages about it.</summary>
public sealed class ClinicDecisionTests : IAsyncLifetime
{
    private const string Email = "sen@example.com";
    private const string AdminId = "65f0c0ffee65f0c0ffee65a1";
    private const string Reason = "Map location does not match PIN";

    private readonly ApiFactory _api;
    private readonly TestWorker _worker;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;

    public ClinicDecisionTests(SharedDependencies shared)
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

    private string Admin => Token(UserRole.Admin, StaffScope.OfAdmin([AdminPermissions.Approve]), AdminId);

    public ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
        await _worker.DisposeAsync();
        _mongo.Dispose();
    }

    [Fact]
    public async Task Approve_MakesTheClinicActiveAndSavesWhoWhenAndTheEvent()
    {
        var id = await RegisterReady();

        var answer = await Read(await Decide(id, "APPROVE"));

        Assert.Equal("ACTIVE", answer.GetProperty("status").GetString());
        var clinic = Assert.Single(await All("clinics"));
        Assert.Equal("ACTIVE", clinic["status"].AsString);
        Assert.Equal("APPROVE", clinic["decision"].AsString);
        Assert.Equal(AdminId, clinic["decidedBy"].ToString());
        Assert.InRange(clinic["decidedAt"].ToUniversalTime(), DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        var audit = Assert.Single(await All("auditLogs"), audit => audit["action"] == "CLINIC_APPROVED");
        Assert.Equal(AdminId, audit["actorId"].ToString());
        Assert.Equal(id, audit["entityId"].ToString());
        Assert.Single(await Events("CLINIC_DECIDED"));
    }

    [Fact]
    public async Task Decide_ByAnyoneWithoutThePermission_IsRefused()
    {
        var id = await RegisterReady();
        var body = new { action = "APPROVE" };

        using var nobody = await Send(HttpMethod.Post, $"/admin/clinics/{id}/decision", token: null, body);
        await ApiErrorTests.ReadError(nobody, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        foreach (var token in new[]
        {
            Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id)),
            Token(UserRole.FrontDesk, StaffScope.OfClinic(id)),
            Token(UserRole.Admin, StaffScope.OfAdmin([AdminPermissions.Settings, AdminPermissions.Audit])),
        })
        {
            using var decision = await Send(HttpMethod.Post, $"/admin/clinics/{id}/decision", token, body);
            using var creation = await Send(HttpMethod.Post, "/admin/clinics", token, Input("roy@example.com"));

            await ApiErrorTests.ReadError(decision, HttpStatusCode.Forbidden, "FORBIDDEN");
            await ApiErrorTests.ReadError(creation, HttpStatusCode.Forbidden, "FORBIDDEN");
        }

        Assert.Equal("PENDING", Assert.Single(await All("clinics"))["status"].AsString);
        Assert.Empty(await Events("CLINIC_DECIDED"));
    }

    [Fact]
    public async Task Search_FindsTheClinicOnlyWhileItIsActive()
    {
        var id = await RegisterReady();
        var owner = Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id), (await Owner())["_id"].ToString()!);
        Assert.False(await IsInSearch(id));

        // Without waiting, so well within the 5 seconds.
        await Read(await Decide(id, "APPROVE"));
        Assert.True(await IsInSearch(id));
        await Read(await Decide(id, "SUSPEND", Reason));
        Assert.False(await IsInSearch(id));
        await Read(await Decide(id, "RESTORE"));
        Assert.True(await IsInSearch(id));
        await Read(await Consent(owner, granted: false));
        Assert.False(await IsInSearch(id));
        await Read(await Consent(owner, granted: true));
        Assert.False(await IsInSearch(id));
    }

    [Fact]
    public async Task Decide_ByTheRootAdmin_Works()
    {
        var id = await RegisterReady();

        using var response = await Send(
            HttpMethod.Post, $"/admin/clinics/{id}/decision", Token(UserRole.RootAdmin, StaffScope.Platform), new { action = "APPROVE" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("REJECT", null)]
    [InlineData("REJECT", "  ")]
    [InlineData("SUSPEND", null)]
    [InlineData("SUSPEND", "")]
    public async Task RejectOrSuspend_WithoutAReason_IsRefused(string action, string? reason)
    {
        var id = await RegisterReady();
        if (action == "SUSPEND")
        {
            await Read(await Decide(id, "APPROVE"));
        }

        using var response = await Decide(id, action, reason);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "REASON_REQUIRED");
        Assert.Equal(action == "SUSPEND" ? "ACTIVE" : "PENDING", Assert.Single(await All("clinics"))["status"].AsString);
    }

    [Theory]
    [InlineData(501, false)]
    [InlineData(500, true)]
    public async Task Reason_IsAtMost500Characters(int length, bool isFine)
    {
        var id = await RegisterReady();

        using var response = await Decide(id, "REJECT", new string('a', length));

        Assert.Equal(isFine ? HttpStatusCode.OK : HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"action":"DELETE"}""")]
    [InlineData("""{"action":7}""")]
    public async Task Decide_WithoutAKnownAction_ChangesNothing(string body)
    {
        var id = await RegisterReady();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/clinics/{id}/decision")
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Admin);

        using var response = await _client.SendAsync(request, Cancel);

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity });
        Assert.Equal("PENDING", Assert.Single(await All("clinics"))["status"].AsString);
    }

    [Theory]
    [InlineData("65f0c0ffee65f0c0ffee65ff")]
    [InlineData("nonsense")]
    public async Task Decide_AboutAnUnknownClinic_Is404(string id)
    {
        using var response = await Decide(id, "APPROVE");

        await ApiErrorTests.ReadError(response, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task AllArrows_FromTheFirstRejectionToTheRestoration()
    {
        var id = await RegisterReady();
        var owner = Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id));

        var rejected = await Read(await Decide(id, "REJECT", $" {Reason} "));
        Assert.Equal(("REJECTED", Reason), (rejected.GetProperty("status").GetString(), rejected.GetProperty("statusReason").GetString()));
        await AssertWrongStatus(id, "APPROVE", "SUSPEND", "RESTORE", "REJECT");
        await Read(await Send(HttpMethod.Post, "/clinic/resubmit", owner));
        await AssertWrongStatus(id, "SUSPEND", "RESTORE");
        await Read(await Decide(id, "APPROVE"));
        await AssertWrongStatus(id, "APPROVE", "REJECT", "RESTORE");
        var suspended = await Read(await Decide(id, "SUSPEND", "Nobody answers the phone"));
        Assert.Equal("Nobody answers the phone", suspended.GetProperty("statusReason").GetString());
        await AssertWrongStatus(id, "APPROVE", "REJECT", "SUSPEND");
        var restored = await Read(await Decide(id, "RESTORE"));

        Assert.Equal("ACTIVE", restored.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, restored.GetProperty("statusReason").ValueKind);
        Assert.Equal(4, (await Events("CLINIC_DECIDED")).Count);
        Assert.Equal(2, (await Events("CLINIC_SUBMITTED")).Count);
    }

    [Fact]
    public async Task Decide_AboutAClosedClinic_IsRefusedUntilItGivesTheConsentAgain()
    {
        var id = await RegisterReady();
        var owner = Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id), (await Owner())["_id"].ToString()!);

        await Read(await Consent(owner, granted: false));
        await AssertWrongStatus(id, "APPROVE", "REJECT", "SUSPEND", "RESTORE");
        await Read(await Consent(owner, granted: true));

        Assert.Equal(2, (await Events("CLINIC_SUBMITTED")).Count);
        await Read(await Decide(id, "APPROVE"));
    }

    [Fact]
    public async Task ApproveAndReject_AtTheSameTime_OnlyOneCounts()
    {
        var id = await RegisterReady();

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Decide(id, i % 2 == 0 ? "APPROVE" : "REJECT", Reason)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await Events("CLINIC_DECIDED"));
        Array.ForEach(answers, answer => answer.Dispose());
    }

    [Fact]
    public async Task Approve_BeforeTheOwnerOpenedTheInvitation_IsRefusedAndRejectWorks()
    {
        var id = await Register();

        using (var early = await Decide(id, "APPROVE"))
        {
            await ApiErrorTests.ReadError(early, HttpStatusCode.Conflict, "OWNER_NOT_CONFIRMED");
        }

        Assert.Equal("PENDING", Assert.Single(await All("clinics"))["status"].AsString);
        await Read(await Decide(id, "REJECT", Reason));
    }

    [Fact]
    public async Task Create_ByAnAdmin_InvitesTheOwnerWhoMustAcceptTheNoticeBeforeTheApproval()
    {
        using var created = await Send(HttpMethod.Post, "/admin/clinics", Admin, Input(Email));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var clinic = await created.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var id = clinic.GetProperty("id").GetString()!;
        Assert.Equal("PENDING", clinic.GetProperty("status").GetString());
        Assert.Empty(await All("consents"));
        Assert.Single(await Events("STAFF_INVITED"));
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "CLINIC_CREATED" && audit["actorId"].ToString() == AdminId);

        // The link of the invitation, as the owner uses it.
        var link = Assert.Single(await All("staffLinks"))["_id"].ToString()!;
        var token = _api.Services.GetRequiredService<StaffLinkToken>().AddressOf(link).Split("#token=")[1];
        using var accepted = await Send(HttpMethod.Post, "/auth/invitations/accept", token: null, new { token, password = "correct horse battery" });
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        using (var early = await Decide(id, "APPROVE"))
        {
            await ApiErrorTests.ReadError(early, HttpStatusCode.Conflict, "OWNER_NOT_CONFIRMED");
        }

        await Read(await Consent(Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id), (await Owner())["_id"].ToString()!), granted: true));
        Assert.Single(await Events("CLINIC_SUBMITTED"));
        var approved = await Read(await Decide(id, "APPROVE"));

        Assert.Equal("ACTIVE", approved.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Create_WithAWrongFieldOrAnEmailInUse_IsRefused()
    {
        await RegisterReady();
        var wrong = Input("roy@example.com");
        wrong["pinCode"] = "012345";

        using var invalid = await Send(HttpMethod.Post, "/admin/clinics", Admin, wrong);
        using var inUse = await Send(HttpMethod.Post, "/admin/clinics", Admin, Input(Email));

        await ApiErrorTests.ReadError(invalid, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        await ApiErrorTests.ReadError(inUse, HttpStatusCode.Conflict, "IN_USE");
        Assert.Single(await All("clinics"));
    }

    [Fact]
    public async Task Email_OfAnInvitationThatNobodyAccepted_IsFreeAfterTheLinkEnds()
    {
        var first = await Register();
        using (var early = await Send(HttpMethod.Post, "/clinics", token: null, Input(Email)))
        {
            await ApiErrorTests.ReadError(early, HttpStatusCode.Conflict, "IN_USE");
        }

        await EndInvitations();
        var second = await Register();

        Assert.Equal(second, (await Owner())["clinicId"].ToString());
        Assert.Single(await All("auditLogs"), audit => audit["action"] == "STAFF_INVITATION_EXPIRED");
        Assert.Single(await All("consents"), consent => consent.TryGetValue("withdrawnAt", out var at) && !at.IsBsonNull);

        // The new owner has not registered the first clinic, so opening the new invitation does not approve it.
        await AcceptInvitation();
        using var old = await Decide(first, "APPROVE");
        await ApiErrorTests.ReadError(old, HttpStatusCode.Conflict, "OWNER_NOT_CONFIRMED");
        await Read(await Decide(second, "APPROVE"));
    }

    [Fact]
    public async Task Email_OfAClinicThatAnAdminCreated_IsFreeForAnAdminOnly()
    {
        using var first = await Send(HttpMethod.Post, "/admin/clinics", Admin, Input(Email));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        await EndInvitations();

        using var stranger = await Send(HttpMethod.Post, "/clinics", token: null, Input(Email));
        using var admin = await Send(HttpMethod.Post, "/admin/clinics", Admin, Input(Email));

        await ApiErrorTests.ReadError(stranger, HttpStatusCode.Conflict, "IN_USE");
        Assert.Equal(HttpStatusCode.Created, admin.StatusCode);
    }

    [Fact]
    public async Task Email_WithAnOpenPasswordLink_IsNotFree()
    {
        await Register();
        await EndInvitations();
        using var reset = await Send(HttpMethod.Post, "/auth/password-reset", token: null, new { email = Email });
        Assert.True(reset.IsSuccessStatusCode);

        using var response = await Send(HttpMethod.Post, "/clinics", token: null, Input(Email));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
    }

    [Fact]
    public async Task Consent_GivenAndWithdrawnManyTimes_DoesNotFloodTheAdmins()
    {
        var id = await RegisterReady();
        var owner = Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id), (await Owner())["_id"].ToString()!);

        for (var i = 0; i < 6; i++)
        {
            await Read(await Consent(owner, granted: false));
            await Read(await Consent(owner, granted: true));
        }

        // One of the registration, and at most three within 15 minutes after that.
        Assert.Equal(4, (await Events("CLINIC_SUBMITTED")).Count);
    }

    [Fact]
    public async Task Email_OfAnAcceptedInvitation_IsNeverFree()
    {
        await RegisterReady();
        await EndInvitations();

        using var response = await Send(HttpMethod.Post, "/clinics", token: null, Input(Email));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("ROOT_ADMIN")]
    [InlineData("DOCTOR")]
    public async Task Email_OfAnInvitedAdminOrDoctor_IsNotFreedByARegistration(string role)
    {
        await Register();
        await EndInvitations();
        await _database.GetCollection<BsonDocument>("staffUsers").UpdateManyAsync(
            FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set("role", role), cancellationToken: Cancel);

        using var response = await Send(HttpMethod.Post, "/clinics", token: null, Input(Email));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
    }

    [Fact]
    public async Task Submitted_TellsTheAdminsWhoApproveAndNotAnUnconfirmedEmail()
    {
        await SaveAdmin("approver@example.com", "ADMIN", [AdminPermissions.Approve]);
        await SaveAdmin("root@example.com", "ROOT_ADMIN", []);
        await SaveAdmin("auditor@example.com", "ADMIN", [AdminPermissions.Audit]);
        await SaveAdmin("suspended@example.com", "ADMIN", [AdminPermissions.Approve], status: "SUSPENDED");
        await SaveAdmin("invited@example.com", "ADMIN", [AdminPermissions.Approve], hasPassword: false);
        await Register();

        // The invitation, two admins, and the skip for the clinic.
        await Deliver(4);

        var messages = (await All("fakeMessages")).Where(message => message["template"].AsString.StartsWith("clinic_", StringComparison.Ordinal)).ToList();
        Assert.Equal(["approver@example.com", "root@example.com"], messages.Select(message => message["to"].AsString).Order());
        Assert.All(messages, message =>
        {
            Assert.Contains("700091", message["text"].AsString, StringComparison.Ordinal);
            Assert.DoesNotContain("Sen Clinic", message.ToString(), StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Submitted_Again_TellsTheClinicToo()
    {
        var id = await RegisterReady();
        await Read(await Decide(id, "REJECT", Reason));
        await Read(await Send(HttpMethod.Post, "/clinic/resubmit", Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id))));

        // The invitation, two submissions, and the skips of the rejection by email and SMS.
        await Deliver(5);

        Assert.Contains(await All("fakeMessages"), message => message["template"] == "clinic_submitted" && message["to"] == Email);

        // The rejection is over, so its message would only confuse.
        Assert.DoesNotContain(await All("fakeMessages"), message => message["template"] == "clinic_rejected");
    }

    [Theory]
    [InlineData("APPROVE", "clinic_approved", false)]
    [InlineData("REJECT", "clinic_rejected", true)]
    [InlineData("SUSPEND", "clinic_suspended", true)]
    [InlineData("RESTORE", "clinic_restored", false)]
    public async Task Decided_TellsTheClinicByEmail_AndBySmsWithoutTheReasonOnceThePhoneIsChecked(string action, string template, bool hasReason)
    {
        var id = await RegisterReady();
        string[] steps = action switch
        {
            "SUSPEND" => ["APPROVE"],
            "RESTORE" => ["APPROVE", "SUSPEND"],
            _ => [],
        };
        foreach (var step in steps)
        {
            await Read(await Decide(id, step, Reason));
        }

        await Read(await Decide(id, action, Reason));
        // The invitation, the submission, and an email and an SMS for each decision. A rejection that counts has no SMS.
        await Deliver(2 + (2 * (steps.Length + 1)) - (action == "REJECT" ? 1 : 0));

        // Only the latest decision is told. The steps before it are over.
        var messages = (await All("fakeMessages")).Where(message => message["to"] != Email || message["template"] != "staff_invited")
            .Where(message => message["template"] != "clinic_submitted").ToList();
        Assert.Equal(action == "REJECT" ? 1 : 2, messages.Count);
        Assert.All(messages, message => Assert.Equal(template, message["template"].AsString));
        var email = Assert.Single(messages, message => message["to"] == Email);
        Assert.Equal(hasReason, email["text"].AsString.Contains(Reason, StringComparison.Ordinal));
        Assert.All(messages.Where(message => message != email), sms =>
        {
            Assert.Equal("+916000000001", sms["to"].AsString);
            Assert.DoesNotContain(Reason, sms["text"].AsString, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Decided_WhenNobodyConfirmedTheEmail_SendsNothingToIt()
    {
        var id = await Register();
        await Read(await Decide(id, "REJECT", Reason));

        // The invitation, and the skips of the submission and of the rejection by email and SMS.
        await Deliver(4);

        Assert.All(await All("fakeMessages"), message => Assert.Equal("staff_invited", message["template"].AsString));
    }

    private static Dictionary<string, object?> Input(string email) => new()
    {
        ["name"] = "Sen Clinic",
        ["email"] = email,
        ["phone"] = "+916000000001",
        ["address"] = new { line1 = "1 Example Road", city = "Kolkata", district = "Kolkata", state = "West Bengal" },
        ["pinCode"] = "700091",
        ["location"] = new { lat = 22.59, lng = 88.42 },
        ["noticeVersion"] = ConsentNotices.CurrentVersion,
        ["locale"] = "en",
    };

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        }
    }

    private async Task<string> Register()
    {
        using var response = await Send(HttpMethod.Post, "/clinics", token: null, Input(Email));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetString()!;
    }

    /// <summary>A clinic whose owner has set a password, so that it can be approved.</summary>
    private async Task<string> RegisterReady()
    {
        var id = await Register();
        await AcceptInvitation();
        return id;
    }

    private Task AcceptInvitation() => _database.GetCollection<BsonDocument>("staffUsers").UpdateManyAsync(
        new BsonDocument("email", Email), Builders<BsonDocument>.Update.Set("passwordHash", "a hash"), cancellationToken: Cancel);

    private Task EndInvitations() => _database.GetCollection<BsonDocument>("staffLinks").UpdateManyAsync(
        FilterDefinition<BsonDocument>.Empty,
        Builders<BsonDocument>.Update.Set("expiresAt", DateTime.UtcNow.AddSeconds(-1)),
        cancellationToken: Cancel);

    private Task SaveAdmin(string email, string role, string[] permissions, string status = "ACTIVE", bool hasPassword = true) =>
        _database.GetCollection<BsonDocument>("staffUsers").InsertOneAsync(
            new BsonDocument
            {
                ["email"] = email,
                ["passwordHash"] = hasPassword ? "a hash" : BsonNull.Value,
                ["role"] = role,
                ["permissions"] = new BsonArray(permissions),
                ["status"] = status,
                ["createdAt"] = DateTime.UtcNow,
                ["updatedAt"] = DateTime.UtcNow,
            },
            cancellationToken: Cancel);

    /// <param name="notifications">
    /// How many messages and skips all events have together. A SENT outbox record is only in the queue, so
    /// the test waits for the results themselves.
    /// </param>
    private async Task Deliver(int notifications)
    {
        await _worker.StartAsync();
        await Eventually.IsTrue(async () =>
            (await All("notifications")).Count(record => record["status"] == "SENT" || record["status"] == "SKIPPED") >= notifications);
        Assert.Equal(notifications, (await All("notifications")).Count);
    }

    private async Task AssertWrongStatus(string id, params string[] actions)
    {
        foreach (var action in actions)
        {
            using var response = await Decide(id, action, Reason);
            await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        }
    }

    private async Task<bool> IsInSearch(string id)
    {
        var byPin = await Read(await Send(HttpMethod.Get, "/search/clinics?pinCode=700091", token: null));
        var byLocation = await Read(await Send(HttpMethod.Get, "/search/clinics?lat=22.6&lng=88.4", token: null));
        var found = new[] { byPin, byLocation }
            .Select(answer => answer.GetProperty("items").EnumerateArray().Any(item => item.GetProperty("id").GetString() == id))
            .ToArray();
        return Assert.Single(found.Distinct());
    }

    private Task<HttpResponseMessage> Decide(string id, string action, string? reason = null) =>
        Send(HttpMethod.Post, $"/admin/clinics/{id}/decision", Admin, new { action, reason });

    private Task<HttpResponseMessage> Consent(string token, bool granted) => Send(
        HttpMethod.Put, "/me/consents/staff_account", token, new { granted, noticeVersion = ConsentNotices.CurrentVersion, locale = "en" });

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1{path}");
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        request.Content = body is null ? null : JsonContent.Create(body);
        return await _client.SendAsync(request, Cancel);
    }

    private string Token(UserRole role, StaffScope scope, string userId = "65f0c0ffee65f0c0ffee65f2") =>
        _api.Services.GetRequiredService<IAccessTokens>().Issue(userId, role, scope).Token;

    private async Task<BsonDocument> Owner() => Assert.Single(await All("staffUsers"), user => user["email"] == Email);

    private async Task<List<BsonDocument>> Events(string type) => [.. (await All("outbox")).Where(record => record["type"] == type)];

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);
}
