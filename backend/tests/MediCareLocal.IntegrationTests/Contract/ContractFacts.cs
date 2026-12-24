using System.Text.RegularExpressions;
using Microsoft.OpenApi;

namespace MediCareLocal.IntegrationTests.Contract;

/// <summary>
/// Writes each operation of an OpenAPI document as short facts, such as "answer 200 body.items[].name: string".
/// Two documents that promise the same have the same facts, however their schemas are named or nested.
/// Limits, patterns and formats are not compared. The tests of each endpoint cover those.
/// </summary>
internal static partial class ContractFacts
{
    private const string Json = "application/json";

    public static SortedDictionary<string, SortedSet<string>> Read(OpenApiDocument document, string removePrefix = "")
    {
        var operations = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var (path, item) in document.Paths)
        {
            var shortPath = path.StartsWith(removePrefix, StringComparison.Ordinal) ? path[removePrefix.Length..] : path;
            foreach (var (method, operation) in item.Operations ?? [])
            {
                operations[Key(method.Method, shortPath)] = Facts(operation, item);
            }
        }

        return operations;
    }

    /// <summary>"GET /doctors/{slug}", without route constraints such as {slug:minlength(1)}.</summary>
    public static string Key(string method, string path) => $"{method} {RouteParameter().Replace(path, "{$1}")}";

    private static SortedSet<string> Facts(OpenApiOperation operation, IOpenApiPathItem item)
    {
        IOpenApiExtension? policy = null;
        operation.Extensions?.TryGetValue("x-policy", out policy);
        var facts = new SortedSet<string>(StringComparer.Ordinal)
        {
            $"operationId: {operation.OperationId}",
            $"x-policy: {(policy as JsonNodeExtension)?.Node}",
        };

        foreach (var parameter in (item.Parameters ?? []).Concat(operation.Parameters ?? []))
        {
            var need = parameter.Required ? "required" : "optional";
            Describe(parameter.Schema, $"{need} {parameter.In} parameter {parameter.Name}", facts, required: null, []);
        }

        Describe(operation.RequestBody?.Content, "request", facts, isRequest: true);
        foreach (var (status, response) in operation.Responses ?? [])
        {
            facts.Add($"answer {status}");
            Describe(response.Content, $"answer {status}", facts, isRequest: false);
        }

        return facts;
    }

    private static void Describe(IDictionary<string, OpenApiMediaType>? content, string name, SortedSet<string> facts, bool isRequest)
    {
        if (content is null || content.Count == 0)
        {
            return;
        }

        // .NET also lists text/json and text/plain next to JSON. The contract only names JSON.
        var types = content.ContainsKey(Json) ? [Json] : content.Keys.ToArray();
        foreach (var type in types)
        {
            var label = type == Json ? $"{name} body" : $"{name} {type} body";
            Describe(content[type].Schema, label, facts, isRequest ? true : null, []);
        }
    }

    // "required" is null where it does not matter: an answer may always send more than it promised.
    private static void Describe(IOpenApiSchema? schema, string name, SortedSet<string> facts, bool? required, IOpenApiSchema[] parents)
    {
        var parts = Parts(schema).ToArray();
        var type = parts.Select(p => p.Type & ~JsonSchemaType.Null).FirstOrDefault(t => t is not null and not 0);
        var values = parts.SelectMany(p => p.Enum ?? []).Where(v => v is not null).Select(v => v.ToString()).Order(StringComparer.Ordinal).ToArray();
        var need = required switch { true => "required ", false => "optional ", null => "" };
        var text = values.Length > 0 ? string.Join('|', values) : type?.ToString().ToLowerInvariant() ?? "any";
        facts.Add($"{need}{name}: {text}");

        // A schema that contains itself is described once.
        if (parts.Any(parents.Contains))
        {
            return;
        }

        IOpenApiSchema[] path = [.. parents, .. parts];
        var requiredNames = parts.SelectMany(p => p.Required ?? new HashSet<string>()).ToHashSet();
        foreach (var (property, value) in parts.SelectMany(p => p.Properties ?? new Dictionary<string, IOpenApiSchema>()))
        {
            Describe(value, $"{name}.{property}", facts, required is null ? null : requiredNames.Contains(property), path);
        }

        foreach (var part in parts)
        {
            if (part.Items is not null)
            {
                Describe(part.Items, $"{name}[]", facts, null, path);
            }

            if (part.AdditionalProperties is not null)
            {
                Describe(part.AdditionalProperties, $"{name}.*", facts, null, path);
            }
        }
    }

    // The schema itself, what it is combined from, and the real one behind "this or null".
    private static IEnumerable<IOpenApiSchema> Parts(IOpenApiSchema? schema)
    {
        if (schema is null)
        {
            return [];
        }

        var real = schema is OpenApiSchemaReference { Target: { } target } ? target : schema;
        var choices = (real.OneOf ?? []).Concat(real.AnyOf ?? []).Where(s => s.Type != JsonSchemaType.Null).ToArray();
        if (choices.Length > 1)
        {
            throw new NotSupportedException("The contract check cannot compare a choice between several schemas yet.");
        }

        return [real, .. (real.AllOf ?? []).Concat(choices).SelectMany(Parts)];
    }

    [GeneratedRegex(@"\{\**(\w+)[^{}]*\}")]
    private static partial Regex RouteParameter();
}
