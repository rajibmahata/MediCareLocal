using System.Net;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Admin;

/// <summary>QA-ADMIN-03: the root admin manages the admins, and somebody can always do that.</summary>
public sealed class AdminAccountTests(SharedDependencies shared) : IAsyncLifetime
{
    private const string RootEmail = "root@example.com";
    private const string AdminEmail = "roy@example.com";
    private const string OwnerEmail = "sen@example.com";
    private const string NewPassword = "another horse battery";

    // No code of an authenticator app works twice, so the tests move the clock. It never passes the real time,
    // because an access token from the future is refused.
    private static readonly TimeSpan Start = TimeSpan.FromMinutes(-10);

    private readonly AdminTestApi _api = new(shared);

    private string _rootId = "";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private string Root => RootToken(_rootId);

    public async ValueTask InitializeAsync()
    {
        _api.Time.Shift = Start;
        (_rootId, _) = await _api.CreateStaff(RootEmail, UserRole.RootAdmin, StaffScope.Platform);
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Create_InvitesAnAdminWithOnlyTheGivenPermissions()
    {
        var admin = await Create("Roy@Example.com", "admin.audit", "admin.approve");

        Assert.Equal(AdminEmail, admin.GetProperty("email").GetString());
        Assert.Equal("ADMIN", admin.GetProperty("role").GetString());
        Assert.Equal(["admin.approve", "admin.audit"], Permissions(admin));
        Assert.True(admin.GetProperty("active").GetBoolean());
        Assert.False(admin.GetProperty("hasPassword").GetBoolean());
        Assert.False(admin.GetProperty("hasTotp").GetBoolean());
        var stored = await _api.Staff(admin.GetProperty("id").GetString()!);
        Assert.Equal("ADMIN", stored["role"].AsString);
        Assert.Single(await _api.Audits("STAFF_CREATED"), audit => audit["actorId"].ToString() == _rootId);
        Assert.Contains(await _api.All("outbox"), record => record["type"] == "STAFF_INVITED");

        var all = (await _api.Read(HttpMethod.Get, "/admin/admins", Root)).EnumerateArray().ToArray();
        Assert.Equal([(RootEmail, "ROOT_ADMIN", true), (AdminEmail, "ADMIN", false)], all.Select(one =>
            (one.GetProperty("email").GetString()!, one.GetProperty("role").GetString()!, one.GetProperty("hasTotp").GetBoolean())));
    }

    [Fact]
    public async Task List_HasNoStaffOfClinicsAndNoSecrets()
    {
        await _api.CreateStaff(OwnerEmail, UserRole.ClinicAdmin, StaffScope.OfClinic(EntityId.New()));

        var one = Assert.Single((await _api.Read(HttpMethod.Get, "/admin/admins", Root)).EnumerateArray());

        Assert.Equal(
            ["active", "email", "hasPassword", "hasTotp", "id", "permissions", "role"],
            one.EnumerateObject().Select(property => property.Name).Order());
    }

    [Fact]
    public async Task Create_Again_SendsANewLinkUntilThePersonHasAPassword()
    {
        var first = await Create(AdminEmail, "admin.audit");
        await _api.AssertError(
            HttpMethod.Post, "/admin/admins", Root, Input(AdminEmail, "admin.approve"), HttpStatusCode.Conflict, "IN_USE");

        var again = await Create(AdminEmail, "admin.audit");

        Assert.Equal(Id(first), Id(again));
        var open = Assert.Single(await _api.All("staffLinks"), link => link["staffUserId"].ToString() == Id(first) && !AdminTestApi.HasEnded(link));
        await _api.AcceptLink(open["_id"].ToString()!);
        await _api.AssertError(
            HttpMethod.Post, "/admin/admins", Root, Input(AdminEmail, "admin.audit"), HttpStatusCode.Conflict, "IN_USE");
    }

    [Fact]
    public async Task Create_MoreThanThreeTimesForOneEmail_IsLimited()
    {
        for (var i = 0; i < 3; i++)
        {
            await Create(AdminEmail, "admin.audit");
        }

        await _api.AssertError(
            HttpMethod.Post, "/admin/admins", Root, Input(AdminEmail, "admin.audit"), HttpStatusCode.TooManyRequests, "RATE_LIMITED");
    }

    [Theory]
    [InlineData("""{"email":"roy","permissions":[]}""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("""{"email":"roy@example.com","permissions":["admin.everything"]}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"email":"roy@example.com","permissions":[0]}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"email":"roy@example.com"}""", HttpStatusCode.UnprocessableEntity)]
    public async Task Create_WithAWrongField_IsRefused(string json, HttpStatusCode status)
    {
        await _api.AssertError(HttpMethod.Post, "/admin/admins", Root, json, status, "VALIDATION_FAILED");
        Assert.Single(await _api.All("staffUsers"));
    }

    [Fact]
    public async Task Update_OfPermissions_CountsAtTheNextLogin()
    {
        var (id, secret) = await _api.CreateStaff(AdminEmail, UserRole.Admin, StaffScope.OfAdmin(["admin.audit"]));
        _api.Time.Shift = Start + TimeSpan.FromMinutes(1);

        var updated = await Update(id, Rights("admin.support", "admin.settings", "admin.settings"));

        Assert.Equal(["admin.settings", "admin.support"], Permissions(updated));
        var token = await LoginToken(AdminEmail, secret);
        await _api.Read(HttpMethod.Get, "/admin/settings", token);
        await _api.AssertError(HttpMethod.Get, "/admin/queue", token, body: null, HttpStatusCode.Forbidden, "FORBIDDEN");
        var audit = Assert.Single(await _api.Audits("ADMIN_PERMISSIONS_CHANGED"));
        Assert.Equal((id, "permissions"), (audit["entityId"].ToString(), Assert.Single(audit["changedFields"].AsBsonArray).AsString));

        Assert.Empty(Permissions(await Update(id, Rights())));
    }

    [Fact]
    public async Task Update_ToInactive_EndsTheSessionsUntilTheAccountIsOpenedAgain()
    {
        var (id, secret) = await _api.CreateStaff(AdminEmail, UserRole.Admin, StaffScope.OfAdmin(["admin.audit"]));
        _api.Time.Shift = Start + TimeSpan.FromMinutes(1);
        await LoginToken(AdminEmail, secret);

        Assert.False((await Update(id, new { active = false })).GetProperty("active").GetBoolean());
        await Update(id, new { active = false });

        Assert.All(
            (await _api.All("refreshTokens")).Where(token => token["userId"].ToString() == id),
            token => Assert.True(token.TryGetValue("revokedAt", out var at) && !at.IsBsonNull));
        _api.Time.Shift = Start + TimeSpan.FromMinutes(2);
        using (var refused = await _api.Login(AdminEmail, secret))
        {
            await ApiErrorTests.ReadError(refused, HttpStatusCode.Unauthorized, "LOGIN_FAILED");
        }

        Assert.Single(await _api.Audits("STAFF_SUSPENDED"));
        Assert.True((await Update(id, new { active = true })).GetProperty("active").GetBoolean());
        _api.Time.Shift = Start + TimeSpan.FromMinutes(3);
        await LoginToken(AdminEmail, secret);
    }

    [Fact]
    public async Task Create_ForAnAccountThatWasClosedBeforeTheFirstLogin_IsRefused()
    {
        var id = Id(await Create(AdminEmail, "admin.audit"));
        await Update(id, new { active = false });

        await _api.AssertError(
            HttpMethod.Post, "/admin/admins", Root, Input(AdminEmail, "admin.audit"), HttpStatusCode.Conflict, "IN_USE");
    }

    [Fact]
    public async Task Update_OfSomebodyWhoIsNoAdmin_Is404()
    {
        var (owner, _) = await _api.CreateStaff(OwnerEmail, UserRole.ClinicAdmin, StaffScope.OfClinic(EntityId.New()));

        foreach (var id in new[] { owner, EntityId.New(), "nonsense" })
        {
            await _api.AssertError(HttpMethod.Patch, $"/admin/admins/{id}", Root, new { active = false }, HttpStatusCode.NotFound, "NOT_FOUND");
            await _api.AssertError(HttpMethod.Post, $"/admin/admins/{id}/totp-reset", Root, body: null, HttpStatusCode.NotFound, "NOT_FOUND");
        }

        Assert.Equal("ACTIVE", (await _api.Staff(owner))["status"].AsString);
    }

    [Fact]
    public async Task LastRootAdmin_CannotBeClosed()
    {
        await AssertIsLast(_rootId);

        // Somebody who never finished the setup, or whose account is closed, cannot manage the admins.
        await _api.CreateStaff("second@example.com", UserRole.RootAdmin, StaffScope.Platform, withTotp: false);
        await AssertIsLast(_rootId);
        var (third, _) = await _api.CreateStaff("third@example.com", UserRole.RootAdmin, StaffScope.Platform);
        await Update(third, new { active = false });
        await AssertIsLast(_rootId);

        await Update(third, new { active = true });
        Assert.False((await Update(_rootId, new { active = false })).GetProperty("active").GetBoolean());
        await AssertIsLast(third);
    }

    [Fact]
    public async Task RootAdmins_WhoAllLeaveAtTheSameTime_LeaveOne()
    {
        var ids = new List<string> { _rootId };
        for (var i = 0; i < 3; i++)
        {
            ids.Add((await _api.CreateStaff($"root{i}@example.com", UserRole.RootAdmin, StaffScope.Platform)).Id);
        }

        var answers = await Task.WhenAll(ids.Select(id => _api.Send(HttpMethod.Patch, $"/admin/admins/{id}", RootToken(id), new { active = false })));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(3, answers.Count(answer => answer.StatusCode == HttpStatusCode.OK));
        Assert.Single(await _api.All("staffUsers"), user => user["status"] == "ACTIVE");
        Array.ForEach(answers, answer => answer.Dispose());
    }

    [Fact]
    public async Task RootAdmin_WhoWasClosed_CanDoNothingWithTheOldToken()
    {
        var (closed, _) = await _api.CreateStaff("second@example.com", UserRole.RootAdmin, StaffScope.Platform);
        await Update(closed, new { active = false });
        var old = RootToken(closed);

        await AssertForbidden(HttpMethod.Patch, $"/admin/admins/{closed}", new { active = true });
        await AssertForbidden(HttpMethod.Post, "/admin/admins", Input(AdminEmail, "admin.audit"));
        await AssertForbidden(HttpMethod.Post, $"/admin/admins/{_rootId}/totp-reset", body: null);

        Assert.Equal("SUSPENDED", (await _api.Staff(closed))["status"].AsString);
        Assert.Equal(2, (await _api.All("staffUsers")).Count);
        Assert.False((await _api.Staff(_rootId))["totpConfirmedAt"].IsBsonNull);

        Task AssertForbidden(HttpMethod method, string path, object? body) =>
            _api.AssertError(method, path, old, body, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task ResetTotp_OfTheOnlyRootAdmin_IsRefusedInTheApp()
    {
        var path = $"/admin/admins/{_rootId}/totp-reset";
        await _api.AssertError(HttpMethod.Post, path, Root, body: null, HttpStatusCode.Conflict, "LAST_ROOT_ADMIN");
        Assert.False((await _api.Staff(_rootId))["totpConfirmedAt"].IsBsonNull);

        var (second, _) = await _api.CreateStaff("second@example.com", UserRole.RootAdmin, StaffScope.Platform);
        await _api.Read(HttpMethod.Post, path, RootToken(second), status: HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ResetTotp_ManyTimes_IsLimited()
    {
        for (var i = 0; i < 20; i++)
        {
            await AssertResetRefused("nobody@example.com", HttpStatusCode.NotFound, "NOT_FOUND");
        }

        await AssertResetRefused("nobody@example.com", HttpStatusCode.TooManyRequests, "RATE_LIMITED");
    }

    [Fact]
    public Task RootAdmin_HasNoListOfPermissions() => _api.AssertError(
        HttpMethod.Patch, $"/admin/admins/{_rootId}", Root, Rights("admin.audit"), HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");

    [Fact]
    public async Task Admins_AreManagedByTheRootAdminOnly()
    {
        var body = Input(AdminEmail, "admin.audit");

        await _api.AssertRefusesOthersThan(permission: null, HttpMethod.Get, "/admin/admins");
        await _api.AssertRefusesOthersThan(permission: null, HttpMethod.Post, "/admin/admins", body);
        await _api.AssertRefusesOthersThan(permission: null, HttpMethod.Patch, $"/admin/admins/{_rootId}", new { active = false });
        await _api.AssertRefusesOthersThan(permission: null, HttpMethod.Post, $"/admin/admins/{_rootId}/totp-reset");
        await _api.AssertRefusesOthersThan(AdminPermissions.Support, HttpMethod.Post, "/admin/staff/totp-reset", new { email = OwnerEmail });
        Assert.Single(await _api.All("staffUsers"));
    }

    [Fact]
    public async Task ResetTotp_OfAClinicAdmin_NeedsTheMailboxAndEndsEverythingOld()
    {
        var (id, secret) = await _api.CreateStaff(OwnerEmail, UserRole.ClinicAdmin, StaffScope.OfClinic(EntityId.New()));
        _api.Time.Shift = Start + TimeSpan.FromMinutes(1);
        await LoginToken(OwnerEmail, secret);

        await ResetStaff("Sen@Example.com");

        // Whoever knows the old password cannot set up an app of their own.
        await _api.AssertError(
            HttpMethod.Post, "/auth/staff/totp", token: null, new { email = OwnerEmail, password = AdminTestApi.Password }, HttpStatusCode.Unauthorized, "LOGIN_FAILED");
        Assert.All(
            (await _api.All("refreshTokens")).Where(token => token["userId"].ToString() == id),
            token => Assert.True(token.TryGetValue("revokedAt", out var at) && !at.IsBsonNull));
        var user = await _api.Staff(id);
        Assert.False(user["passwordHash"].IsBsonNull);
        Assert.True(user["totpSecret"].IsBsonNull && user["totpConfirmedAt"].IsBsonNull);
        var audit = Assert.Single(await _api.Audits("STAFF_TOTP_RESET"));
        Assert.Equal(id, audit["entityId"].ToString());

        var link = Assert.Single(await _api.All("staffLinks"), link => link["staffUserId"].ToString() == id && !AdminTestApi.HasEnded(link));
        await _api.AcceptLink(link["_id"].ToString()!, NewPassword);
        var fresh = await _api.EnrolTotp(OwnerEmail, NewPassword);
        Assert.NotEqual(secret, fresh);
        using var login = await _api.Login(OwnerEmail, fresh, NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task ResetTotp_TellsThePersonByEmail()
    {
        await _api.CreateStaff(OwnerEmail, UserRole.ClinicAdmin, StaffScope.OfClinic(EntityId.New()));

        await ResetStaff(OwnerEmail);
        await _api.Worker.StartAsync();

        await Eventually.IsTrue(async () => (await _api.All("fakeMessages")).Exists(message => message["template"] == "totp_reset"));
        var email = Assert.Single(await _api.All("fakeMessages"), message => message["template"] == "totp_reset");
        Assert.Equal(OwnerEmail, email["to"].AsString);
        Assert.Contains("https://app.example.com/set-password#token=", email["text"].AsString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResetTotp_WithoutASecondFactorOrForAClosedAccount_IsRefused()
    {
        await _api.CreateStaff(OwnerEmail, UserRole.FrontDesk, StaffScope.OfClinic(EntityId.New()), withTotp: false);
        await AssertResetRefused(OwnerEmail, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        var (id, _) = await _api.CreateStaff("closed@example.com", UserRole.ClinicAdmin, StaffScope.OfClinic(EntityId.New()));
        await _api.Database.GetCollection<BsonDocument>("staffUsers").UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(id)), Builders<BsonDocument>.Update.Set("status", "SUSPENDED"), cancellationToken: Cancel);
        await AssertResetRefused("closed@example.com", HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");

        await AssertResetRefused("nobody@example.com", HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertResetRefused("nobody", HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task ResetTotp_OfAnAdmin_IsForTheRootAdminOnly()
    {
        var (id, _) = await _api.CreateStaff(AdminEmail, UserRole.Admin, StaffScope.OfAdmin(["admin.audit"]));

        await AssertResetRefused(AdminEmail, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertResetRefused(RootEmail, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.False((await _api.Staff(id))["totpConfirmedAt"].IsBsonNull);

        await _api.Read(HttpMethod.Post, $"/admin/admins/{id}/totp-reset", Root, status: HttpStatusCode.NoContent);
        Assert.True((await _api.Staff(id))["totpConfirmedAt"].IsBsonNull);
    }

    [Fact]
    public async Task ResetTotp_OfTheRootAdminOnTheServer_GivesTheLinkAndSendsNothing()
    {
        await using var services = _api.Worker.NewScope();
        var handler = ActivatorUtilities.CreateInstance<ResetRootAdminTotpHandler>(services.ServiceProvider);
        await _api.CreateStaff(AdminEmail, UserRole.Admin, StaffScope.OfAdmin([]));
        var events = (await _api.All("outbox")).Count;

        Assert.False((await handler.HandleAsync(AdminEmail, Cancel)).IsSuccess);
        Assert.False((await handler.HandleAsync("nobody@example.com", Cancel)).IsSuccess);
        var lost = (await handler.HandleAsync(RootEmail, Cancel)).Value;
        var link = (await handler.HandleAsync(RootEmail, Cancel)).Value;

        Assert.Equal(events, (await _api.All("outbox")).Count);
        Assert.NotEqual(lost.Address, link.Address);
        Assert.Single(await _api.All("staffLinks"), one => one["staffUserId"].ToString() == _rootId && !AdminTestApi.HasEnded(one));
        await _api.AcceptLink(link.Address.Split("#token=")[1].Split('.')[0], NewPassword);
        using var login = await _api.Login(RootEmail, await _api.EnrolTotp(RootEmail, NewPassword), NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    private static object Input(string email, params string[] permissions) => new { email, permissions };

    private static object Rights(params string[] permissions) => new { permissions };

    private static string Id(JsonElement admin) => admin.GetProperty("id").GetString()!;

    private static string[] Permissions(JsonElement admin) =>
        [.. admin.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()!)];

    private Task<JsonElement> Create(string email, params string[] permissions) =>
        _api.Read(HttpMethod.Post, "/admin/admins", Root, Input(email, permissions), HttpStatusCode.Created);

    private Task<JsonElement> Update(string id, object change) => _api.Read(HttpMethod.Patch, $"/admin/admins/{id}", Root, change);

    private Task AssertIsLast(string id) =>
        _api.AssertError(HttpMethod.Patch, $"/admin/admins/{id}", RootToken(id), new { active = false }, HttpStatusCode.Conflict, "LAST_ROOT_ADMIN");

    private string RootToken(string id) => _api.Token(UserRole.RootAdmin, StaffScope.Platform, id);

    private Task ResetStaff(string email) => _api.Read(
        HttpMethod.Post, "/admin/staff/totp-reset", _api.AdminToken(AdminPermissions.Support), new { email }, HttpStatusCode.NoContent);

    private Task AssertResetRefused(string email, HttpStatusCode status, string code) => _api.AssertError(
        HttpMethod.Post, "/admin/staff/totp-reset", _api.AdminToken(AdminPermissions.Support), new { email }, status, code);

    private async Task<string> LoginToken(string email, string? secret)
    {
        using var response = await _api.Login(email, secret);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancel)).RootElement.GetProperty("accessToken").GetString()!;
    }
}
