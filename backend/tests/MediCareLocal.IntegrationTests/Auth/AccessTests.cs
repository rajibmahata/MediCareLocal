using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Access;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MediCareLocal.IntegrationTests.Auth;

public sealed class AccessTests(SharedDependencies shared) : IAsyncLifetime
{
    private const string UserId = "65f0c0ffee65f0c0ffee65f1";

    private readonly ApiFactory _api = new(shared.Settings) { WithTestControllers = true };
    private HttpClient _client = null!;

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
    }

    [Theory]
    [InlineData("forgotten")]
    [InlineData("unnamed")]
    public async Task Endpoint_WithoutANamedPolicy_IsClosedToEveryone(string path)
    {
        using var anonymous = await Get(path, token: null);
        using var patient = await Get(path, Token(UserRole.Patient));
        using var admin = await Get(path, Token(UserRole.RootAdmin));

        await ApiErrorTests.ReadError(anonymous, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await ApiErrorTests.ReadError(patient, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(admin, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Theory]
    [InlineData("public", null, HttpStatusCode.OK)]
    [InlineData("authenticated", null, HttpStatusCode.Unauthorized)]
    [InlineData("authenticated", UserRole.Patient, HttpStatusCode.OK)]
    [InlineData("authenticated", UserRole.Doctor, HttpStatusCode.OK)]
    [InlineData("patient", null, HttpStatusCode.Unauthorized)]
    [InlineData("patient", UserRole.Patient, HttpStatusCode.OK)]
    [InlineData("patient", UserRole.ClinicAdmin, HttpStatusCode.Forbidden)]
    [InlineData("patient", UserRole.RootAdmin, HttpStatusCode.Forbidden)]
    public async Task Policy_LetsInOnlyItsRoles(string path, UserRole? role, HttpStatusCode expected)
    {
        using var response = await Get(path, role is { } known ? Token(known) : null);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("doctor", UserRole.Doctor)]
    [InlineData("clinicAdmin", UserRole.ClinicAdmin)]
    [InlineData("clinicStaff", UserRole.ClinicAdmin, UserRole.FrontDesk)]
    [InlineData("doctorOrClinicAdmin", UserRole.Doctor, UserRole.ClinicAdmin)]
    [InlineData("doctorOrClinicStaff", UserRole.Doctor, UserRole.ClinicAdmin, UserRole.FrontDesk)]
    [InlineData("patientOrClinicStaff", UserRole.Patient, UserRole.ClinicAdmin, UserRole.FrontDesk)]
    [InlineData("rootAdmin", UserRole.RootAdmin)]
    [InlineData("admin.audit", UserRole.RootAdmin)]
    public async Task StaffPolicy_LetsInItsRolesAndNoOther(string path, params UserRole[] allowed)
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            using var response = await Get(path, Token(role));
            Assert.Equal(allowed.Contains(role) ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task AdminPolicy_NeedsItsOwnPermissionAndTheAdminRole()
    {
        using var right = await Get("admin.audit", Token(UserRole.Admin, scope: StaffScope.OfAdmin(["admin.audit", "admin.support"])));
        using var other = await Get("admin.audit", Token(UserRole.Admin, scope: StaffScope.OfAdmin(["admin.support"])));
        using var notAdmin = await Get("admin.audit", Token(UserRole.ClinicAdmin, scope: StaffScope.OfAdmin(["admin.audit"])));

        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, notAdmin.StatusCode);
    }

    [Theory]
    [InlineData(null, ActorType.Anonymous, null)]
    [InlineData(UserRole.Patient, ActorType.Patient, UserId)]
    [InlineData(UserRole.FrontDesk, ActorType.Staff, UserId)]
    public async Task Caller_IsThePersonOfTheToken(UserRole? role, ActorType type, string? id)
    {
        using var response = await Get("public", role is { } known ? Token(known) : null);

        Assert.Equal(new Actor(type, id), await response.Content.ReadFromJsonAsync<Actor>(Cancel));
    }

    [Fact]
    public async Task Caller_ReachesOnlyTheDataThatTheTokenNames()
    {
        const string OwnId = "65f0c0ffee65f0c0ffee65f2";
        var clinic = StaffScope.OfClinic(OwnId);

        Assert.Equal(("None", null), await Whose(null));
        Assert.Equal(("Patient", UserId), await Whose(Token(UserRole.Patient)));
        Assert.Equal(("Doctor", OwnId), await Whose(Token(UserRole.Doctor, scope: StaffScope.OfDoctor(OwnId))));
        Assert.Equal(("Clinic", OwnId), await Whose(Token(UserRole.ClinicAdmin, scope: clinic)));
        Assert.Equal(("Clinic", OwnId), await Whose(Token(UserRole.FrontDesk, scope: clinic)));
        Assert.Equal(("Platform", null), await Whose(Token(UserRole.Admin)));
        Assert.Equal(("Platform", null), await Whose(Token(UserRole.RootAdmin)));

        // A token without the id, or with the id of another role, reaches nothing.
        Assert.Equal(("None", null), await Whose(Token(UserRole.ClinicAdmin)));
        Assert.Equal(("None", null), await Whose(Token(UserRole.Doctor, scope: clinic)));
        Assert.Equal(("None", null), await Whose(Token(UserRole.Doctor, key: "another-key-that-is-long-enough-to-sign", scope: StaffScope.OfDoctor(OwnId))));
    }

    [Fact]
    public async Task Token_ThatEndedOrHasAnotherKeyOrWasChanged_IsRefused()
    {
        var good = Token(UserRole.Patient);
        var ended = Token(UserRole.Patient, time: new ShiftedTime { Shift = TimeSpan.FromMinutes(-15.1) });
        var forged = Token(UserRole.Patient, key: "another-key-that-is-long-enough-to-sign");
        var parts = good.Split('.');
        var unsigned = $"{Convert.ToBase64String("""{"alg":"none","typ":"JWT"}"""u8).TrimEnd('=')}.{parts[1]}.";
        var changed = $"{parts[0]}.{Token(UserRole.RootAdmin).Split('.')[1]}.{parts[2]}";

        foreach (var token in new[] { ended, forged, unsigned, changed, "nonsense" })
        {
            using var refused = await Get("authenticated", token);
            await ApiErrorTests.ReadError(refused, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }

        using var accepted = await Get("authenticated", good);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    private string Token(UserRole role, string? key = null, TimeProvider? time = null, StaffScope? scope = null)
    {
        var options = key is null
            ? _api.Services.GetRequiredService<IOptions<JwtOptions>>()
            : Options.Create(new JwtOptions { SigningKey = key });
        IAccessTokens tokens = new AccessTokens(options, time ?? TimeProvider.System);
        return tokens.Issue(UserId, role, scope).Token;
    }

    private async Task<(string? Type, string? Id)> Whose(string? token)
    {
        using var response = await Get("/tenant-probe/whose", token);
        var tenant = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        return (Enum.GetName((TenantType)tenant.GetProperty("type").GetInt32()), tenant.GetProperty("id").GetString());
    }

    private async Task<HttpResponseMessage> Get(string path, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri("http://localhost/access/"), path));
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request, Cancel);
    }
}
