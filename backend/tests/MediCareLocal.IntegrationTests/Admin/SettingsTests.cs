using System.Net;
using System.Text.Json;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.IntegrationTests.Admin;

/// <summary>QA-ADMIN-02, the part about the settings. That a hold uses the setting is in <c>HoldTests</c>.</summary>
public sealed class SettingsTests(SharedDependencies shared) : IAsyncLifetime
{
    private readonly AdminTestApi _api = new(shared);

    private string Admin => _api.AdminToken(AdminPermissions.Settings);

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Settings_BeforeAnyChange_AreTheDefaults()
    {
        AssertSettings(await Get(), holdMinutes: 5, hideLimit: 10, maxUpcomingBookings: 5, "en", "hi", "bn");
        Assert.Empty(await _api.All("settings"));
    }

    [Fact]
    public async Task Update_ChangesAndAuditsOnlyWhatIsDifferent()
    {
        AssertSettings(await Update(new { holdMinutes = 3, hideLimit = 10 }), 3, 10, 5, "en", "hi", "bn");
        AssertSettings(await Update("""{"locales":["bn","en"]}"""), 3, 10, 5, "en", "bn");
        AssertSettings(await Get(), 3, 10, 5, "en", "bn");
        AssertSettings(await Update(new { }), 3, 10, 5, "en", "bn");

        var audits = await _api.Audits("SETTING_CHANGED");
        Assert.Equal(["booking.holdMinutes", "app.locales"], audits.Select(audit => audit["entityId"].AsString));
        Assert.All(audits, audit =>
        {
            Assert.Equal("65f0c0ffee65f0c0ffee65a1", audit["actorId"].ToString());
            Assert.Equal("setting", audit["entityType"].AsString);
            Assert.Equal(["value"], audit["changedFields"].AsBsonArray.Select(field => field.AsString));
        });
        Assert.All(await _api.All("settings"), setting => Assert.Equal("65f0c0ffee65f0c0ffee65a1", setting["updatedBy"].ToString()));
    }

    [Theory]
    [InlineData("""{"holdMinutes":1}""", "holdMinutes")]
    [InlineData("""{"holdMinutes":16}""", "holdMinutes")]
    [InlineData("""{"hideLimit":-1}""", "hideLimit")]
    [InlineData("""{"hideLimit":11}""", "hideLimit")]
    [InlineData("""{"maxUpcomingBookings":0}""", "maxUpcomingBookings")]
    [InlineData("""{"maxUpcomingBookings":21}""", "maxUpcomingBookings")]
    [InlineData("""{"locales":[]}""", "locales")]
    [InlineData("""{"locales":["hi","bn"]}""", "locales")]
    [InlineData("""{"locales":["en","en"]}""", "locales")]
    [InlineData("""{"locales":["en","ta"]}""", "locales")]
    [InlineData("""{"holdMinutes":4,"hideLimit":11}""", "hideLimit")]
    public async Task Update_OutsideTheLimits_ChangesNothing(string json, string field)
    {
        using var response = await _api.Send(HttpMethod.Patch, "/admin/settings", Admin, json);

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal([field], error.GetProperty("fields").EnumerateObject().Select(property => property.Name));
        Assert.Empty(await _api.All("settings"));
    }

    [Theory]
    [InlineData("""{"holdMinutes":2,"hideLimit":0,"maxUpcomingBookings":1,"locales":["en"]}""")]
    [InlineData("""{"holdMinutes":15,"hideLimit":10,"maxUpcomingBookings":20,"locales":["en","hi","bn"]}""")]
    public async Task Update_AtTheLimits_IsFine(string json) =>
        await _api.Read(HttpMethod.Patch, "/admin/settings", Admin, json);

    [Theory]
    [InlineData("""{"locales":["fr"]}""")]
    [InlineData("""{"locales":[0]}""")]
    [InlineData("""{"holdMinutes":"4"}""")]
    public Task Update_WithAnUnknownValue_Is400(string json) =>
        _api.AssertError(HttpMethod.Patch, "/admin/settings", Admin, json, HttpStatusCode.BadRequest, "VALIDATION_FAILED");

    [Fact]
    public async Task Update_OfTheSameSettingByManyAtOnce_LosesNoRequest()
    {
        var answers = await Task.WhenAll(Enumerable.Range(2, 8).Select(minutes => Update(new { holdMinutes = minutes })));

        Assert.Equal(Enumerable.Range(2, 8), answers.Select(answer => answer.GetProperty("holdMinutes").GetInt32()));
        Assert.Single(await _api.All("settings"));
    }

    [Fact]
    public async Task Settings_AreOnlyForAdminsWithThePermission()
    {
        await _api.AssertRefusesOthersThan(AdminPermissions.Settings, HttpMethod.Get, "/admin/settings");
        await _api.AssertRefusesOthersThan(AdminPermissions.Settings, HttpMethod.Patch, "/admin/settings", new { holdMinutes = 3 });
        Assert.Empty(await _api.All("settings"));
    }

    [Fact]
    public async Task PublicSettings_AreTheLanguagesAndNothingElse()
    {
        await Update("""{"locales":["en","hi"],"holdMinutes":3}""");

        var settings = await _api.Read(HttpMethod.Get, "/public/settings", token: null);

        Assert.Equal("""{"locales":["en","hi"]}""", settings.GetRawText());
    }

    private static void AssertSettings(JsonElement settings, int holdMinutes, int hideLimit, int maxUpcomingBookings, params string[] locales)
    {
        Assert.Equal(holdMinutes, settings.GetProperty("holdMinutes").GetInt32());
        Assert.Equal(hideLimit, settings.GetProperty("hideLimit").GetInt32());
        Assert.Equal(maxUpcomingBookings, settings.GetProperty("maxUpcomingBookings").GetInt32());
        Assert.Equal(locales, settings.GetProperty("locales").EnumerateArray().Select(locale => locale.GetString()!));
    }

    private Task<JsonElement> Get() => _api.Read(HttpMethod.Get, "/admin/settings", Admin);

    private Task<JsonElement> Update(object change) => _api.Read(HttpMethod.Patch, "/admin/settings", Admin, change);
}
