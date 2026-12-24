using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediCareLocal.IntegrationTests;

public sealed class ApiErrorTests(SharedDependencies shared) : IAsyncLifetime
{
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

    [Fact]
    public async Task UnexpectedError_Is500WithCodeMessageAndTraceIdOnly()
    {
        using var response = await _client.GetAsync(Address("/probe/throw"), Cancel);

        var error = await ReadError(response, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.Equal(["code", "message", "traceId"], error.EnumerateObject().Select(property => property.Name));
        Assert.DoesNotContain("Broken", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Probe", error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/probe/fail", HttpStatusCode.Conflict, "SLOT_UNAVAILABLE")]
    [InlineData("/probe/missing", HttpStatusCode.NotFound, "NOT_FOUND")]
    [InlineData("/no/such/address", HttpStatusCode.NotFound, "NOT_FOUND")]
    [InlineData("/probe/patient", HttpStatusCode.MethodNotAllowed, "VALIDATION_FAILED")]
    public async Task ExpectedError_HasTheSameShape(string path, HttpStatusCode status, string code)
    {
        using var response = await _client.GetAsync(Address(path), Cancel);

        await ReadError(response, status, code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("""{ "name": 5 }""")]
    public async Task UnreadableRequest_Is400AndNamesNoneOfOurClasses(string json)
    {
        using var body = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await _client.PostAsync(Address("/probe/patient"), body, Cancel);

        var error = await ReadError(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.DoesNotContain("PatientInput", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidField_Is422AndNamesTheField()
    {
        using var response = await _client.PostAsJsonAsync(
            Address("/probe/patient"), new { name = new string('a', 21), phone = "1", email = "a" }, Cancel);

        var error = await ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal(["name"], error.GetProperty("fields").EnumerateObject().Select(field => field.Name));
    }

    // By default Serilog has one logger for the whole process, and the first API that stops closes it.
    // An API that was still starting then had no logs and no trace ids.
    [Fact]
    public async Task Logging_WhenAnotherApiInTheProcessStops_KeepsWorking()
    {
        await using (var other = new ApiFactory(shared.Settings))
        {
            other.CreateClient().Dispose();
        }

        var logger = _api.Services.GetRequiredService<ILoggerFactory>().CreateLogger("MadeLater");

        Assert.True(logger.IsEnabled(LogLevel.Error));
    }

    internal static async Task<JsonElement> ReadError(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var error = Assert.Single(body.EnumerateObject()).Value;
        Assert.Equal(code, error.GetProperty("code").GetString());
        Assert.NotEmpty(error.GetProperty("message").GetString()!);
        Assert.Matches("^[0-9a-f]{32}$", error.GetProperty("traceId").GetString());
        return error;
    }

    private static Uri Address(string path) => new(path, UriKind.Relative);
}
