using System.Reflection;
using System.Xml.Linq;

namespace MediCareLocal.ArchitectureTests;

public sealed class LayerTests
{
    public static TheoryData<string> Layers => [.. LayerRules.Layers];

    [Theory]
    [MemberData(nameof(Layers))]
    public void ProjectFile_ReferencesOnlyWhatItsLayerAllows(string layer)
    {
        var project = XDocument.Load(Path.Combine(SourceFolder(), $"MediCareLocal.{layer}", $"MediCareLocal.{layer}.csproj"));
        var projects = project.Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value.Replace('\\', '/')));
        var packages = project.Descendants("PackageReference").Select(e => e.Attribute("Include")!.Value);

        Assert.Empty(LayerRules.Violations(layer, projects.Concat(packages)));
    }

    // Also catches a type that arrives through another package.
    [Theory]
    [MemberData(nameof(Layers))]
    public void CompiledCode_UsesOnlyWhatItsLayerAllows(string layer)
    {
        var references = Assembly.Load($"MediCareLocal.{layer}").GetReferencedAssemblies().Select(a => a.Name!);

        Assert.Empty(LayerRules.Violations(layer, references));
    }

    [Fact]
    public void SourceFolder_EveryProjectHasALayerRule()
    {
        var projects = Directory.GetDirectories(SourceFolder())
            .Select(folder => Path.GetFileName(folder)["MediCareLocal.".Length..]);

        Assert.Equal(LayerRules.Layers.Order(), projects.Order());
    }

    [Theory]
    [InlineData("Domain", "MediCareLocal.Application")]
    [InlineData("Domain", "MongoDB.Driver")]
    [InlineData("Domain", "Microsoft.Extensions.Logging.Abstractions")]
    [InlineData("Application", "MediCareLocal.Infrastructure")]
    [InlineData("Application", "MongoDB.Driver")]
    [InlineData("Application", "RabbitMQ.Client")]
    [InlineData("Application", "Microsoft.AspNetCore.Http.Abstractions")]
    [InlineData("Infrastructure", "MediCareLocal.Api")]
    [InlineData("Api", "MediCareLocal.Worker")]
    [InlineData("Api", "MongoDB.Driver")]
    [InlineData("Worker", "MediCareLocal.Api")]
    [InlineData("Worker", "RabbitMQ.Client")]
    public void Violations_WhenDirectionIsWrong_ReportsTheReference(string layer, string reference)
    {
        Assert.Equal([reference], LayerRules.Violations(layer, [reference]));
    }

    private static string SourceFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "MediCareLocal.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("MediCareLocal.slnx was not found.");
        }

        return Path.Combine(folder.FullName, "src");
    }
}
