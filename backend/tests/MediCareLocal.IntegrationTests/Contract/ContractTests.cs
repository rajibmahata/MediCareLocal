using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Reader;

namespace MediCareLocal.IntegrationTests.Contract;

/// <summary>The running API and docs/api/openapi.yaml promise the same.</summary>
public sealed class ContractTests(SharedDependencies shared)
{
    private const string SampleContract = """
        openapi: 3.1.0
        info: { title: Sample, version: 0.1.0 }
        paths:
          /samples/{sampleId}:
            get:
              operationId: getSample
              x-policy: public
              parameters:
                - { name: sampleId, in: path, required: true, schema: { type: string } }
                - { name: limit, in: query, schema: { type: integer, minimum: 1 } }
              responses:
                '200': { description: Found, content: { application/json: { schema: { $ref: '#/components/schemas/Sample' } } } }
                '204': { description: Empty }
          /samples:
            post:
              operationId: addSample
              x-policy: clinicStaff
              requestBody: { required: true, content: { application/json: { schema: { type: object, required: [name], properties: { name: { type: string }, note: { type: string } } } } } }
              responses:
                '201': { description: Added }
        components:
          schemas:
            Owner: { type: object, properties: { name: { type: string } } }
            Sample:
              allOf:
                - { type: object, required: [id], properties: { id: { type: string }, count: { type: integer } } }
                - { type: object, properties: { owner: { $ref: '#/components/schemas/Owner' }, others: { type: array, items: { $ref: '#/components/schemas/Owner' } } } }
        """;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Api_WhenComparedWithOpenApiYaml_HasNoDifferences()
    {
        await using var api = new ApiFactory(shared.Settings);
        var contract = ReadYaml(await File.ReadAllTextAsync(ContractFile("openapi.yaml"), Cancel));
        var notBuiltYet = (await File.ReadAllLinesAsync(ContractFile("not-built-yet.txt"), Cancel))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToArray();

        var differences = ContractCheck.Differences(contract, await ReadApi(api), notBuiltYet);

        Assert.True(differences.Length == 0, string.Join(Environment.NewLine, differences));
    }

    // An endpoint that is hidden from the description would also be hidden from the check above.
    [Fact]
    public async Task Endpoints_WhenNotHealthOrDescription_AreAllInTheDescription()
    {
        await using var api = new ApiFactory(shared.Settings);
        var described = ContractFacts.Read(await ReadApi(api)).Keys;

        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => (Path: "/" + e.RoutePattern.RawText!.TrimStart('/'), Methods: e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"]))
            .Where(e => !e.Path.StartsWith("/health/", StringComparison.Ordinal) && !e.Path.StartsWith("/openapi/", StringComparison.Ordinal))
            .SelectMany(e => e.Methods.Select(method => ContractFacts.Key(method, e.Path)));

        Assert.Empty(endpoints.Except(described));
    }

    [Fact]
    public async Task Description_WhenInProduction_IsNotServed()
    {
        await using var api = new ApiFactory(shared.Settings);
        await using var production = api.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        using var client = production.CreateClient();

        using var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), Cancel);

        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Check_WhenTheApiMatches_FindsNothing() =>
        Assert.Empty(await SampleDifferences(SampleContract));

    [Theory]
    [InlineData("operationId: getSample", "operationId: readSample", "GET /samples/{sampleId}: only in openapi.yaml: operationId: readSample")]
    [InlineData("x-policy: clinicStaff", "x-policy: doctor", "POST /samples: only in the API: x-policy: clinicStaff")]
    [InlineData("/samples:", "/examples:", "POST /samples: in the API, not in openapi.yaml")]
    [InlineData("/samples:", "/examples:", "POST /examples: in openapi.yaml, not in the API")]
    [InlineData("name: limit", "name: max", "GET /samples/{sampleId}: only in openapi.yaml: optional Query parameter max: integer")]
    [InlineData("'204'", "'404'", "GET /samples/{sampleId}: only in openapi.yaml: answer 404")]
    [InlineData("count: { type: integer }", "count: { type: string }", "GET /samples/{sampleId}: only in openapi.yaml: answer 200 body.count: string")]
    [InlineData("properties: { name: { type: string } } }", "properties: { title: { type: string } } }", "GET /samples/{sampleId}: only in openapi.yaml: answer 200 body.others[].title: string")]
    [InlineData("required: [name]", "required: [name, note]", "POST /samples: only in openapi.yaml: required request body.note: string")]
    [InlineData(", note: { type: string }", "", "POST /samples: only in the API: optional request body.note: string")]
    public async Task Check_WhenTheContractDiffers_NamesTheDifference(string from, string to, string expected)
    {
        Assert.Contains(from, SampleContract, StringComparison.Ordinal);

        Assert.Contains(expected, await SampleDifferences(SampleContract.Replace(from, to, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Check_WhenABuiltOperationIsListedAsNotBuilt_SaysSo() =>
        Assert.Equal(
            ["POST /samples: built, so remove it from not-built-yet.txt"],
            await SampleDifferences(SampleContract, "POST /samples"));

    private async Task<string[]> SampleDifferences(string contract, params string[] notBuiltYet)
    {
        await using var api = new ApiFactory(shared.Settings);
        await using var withSample = api.WithWebHostBuilder(b => b.ConfigureServices(services =>
            services.AddControllers().AddApplicationPart(typeof(SampleController).Assembly)));
        var description = await ReadApi(withSample);

        // The sample stands alone, whatever the real API offers by now.
        foreach (var path in description.Paths.Keys.Where(p => !p.StartsWith($"{ContractCheck.Prefix}/samples", StringComparison.Ordinal)).ToArray())
        {
            description.Paths.Remove(path);
        }

        return ContractCheck.Differences(ReadYaml(contract), description, notBuiltYet);
    }

    private static async Task<OpenApiDocument> ReadApi(WebApplicationFactory<Program> api)
    {
        using var client = api.CreateClient();
        return Read(await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Cancel), "json");
    }

    private static OpenApiDocument ReadYaml(string text) => Read(text, "yaml");

    private static OpenApiDocument Read(string text, string format)
    {
        var settings = new OpenApiReaderSettings();
        settings.AddYamlReader();
        var result = OpenApiDocument.Parse(text, format, settings);
        Assert.Empty(result.Diagnostic?.Errors ?? []);
        return result.Document!;
    }

    private static string ContractFile(string name)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "docs", "api", name)))
        {
            folder = folder.Parent ?? throw new InvalidOperationException($"docs/api/{name} was not found.");
        }

        return Path.Combine(folder.FullName, "docs", "api", name);
    }
}
