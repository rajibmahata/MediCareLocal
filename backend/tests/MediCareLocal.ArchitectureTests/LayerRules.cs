namespace MediCareLocal.ArchitectureTests;

/// <summary>What each layer may use. Domain is the centre, and every arrow points towards it.</summary>
internal static class LayerRules
{
    private const string Prefix = "MediCareLocal.";

    private static readonly Dictionary<string, string[]> AllowedLayers = new()
    {
        ["Domain"] = [],
        ["Application"] = ["Domain"],
        ["Infrastructure"] = ["Domain", "Application"],
        ["Api"] = ["Domain", "Application", "Infrastructure"],
        ["Worker"] = ["Domain", "Application", "Infrastructure"],
    };

    // Domain uses the .NET base library only. Application may also use FluentValidation and the
    // .NET abstractions for logging, options and so on, but no database, queue or web library.
    private static readonly Dictionary<string, string[]> AllowedLibraries = new()
    {
        ["Domain"] = ["System", "netstandard", "mscorlib"],
        ["Application"] = ["System", "netstandard", "mscorlib", "Microsoft.Extensions", "FluentValidation"],
    };

    // Api and Worker are wiring only. They reach the database and the queue through Application.
    private static readonly Dictionary<string, string[]> ForbiddenLibraries = new()
    {
        ["Api"] = ["MongoDB", "RabbitMQ"],
        ["Worker"] = ["MongoDB", "RabbitMQ"],
    };

    public static IEnumerable<string> Layers => AllowedLayers.Keys;

    /// <summary>The references that the layer must not have. Empty means that the layer is clean.</summary>
    public static string[] Violations(string layer, IEnumerable<string> references) =>
        [.. references.Where(reference => !IsAllowed(layer, reference))];

    private static bool IsAllowed(string layer, string reference)
    {
        if (reference.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return AllowedLayers[layer].Contains(reference[Prefix.Length..]);
        }

        if (ForbiddenLibraries.TryGetValue(layer, out var forbidden) && IsAnyOf(forbidden, reference))
        {
            return false;
        }

        return !AllowedLibraries.TryGetValue(layer, out var allowed) || IsAnyOf(allowed, reference);
    }

    private static bool IsAnyOf(string[] libraries, string reference) =>
        libraries.Any(library => reference == library || reference.StartsWith(library + ".", StringComparison.Ordinal));
}
