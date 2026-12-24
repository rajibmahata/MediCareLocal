using System.Text.Json;
using MediCareLocal.Api.Errors;
using MediCareLocal.Application.Results;

namespace MediCareLocal.UnitTests.Errors;

public sealed class ErrorCodeTests
{
    [Fact]
    public void ErrorCodes_AreTheOnesOfTheContract()
    {
        var contract = File.ReadLines(ContractPath())
            .SkipWhile(line => line.Trim() != "ErrorCode:")
            .SkipWhile(line => line.Trim() != "enum:")
            .Skip(1)
            .TakeWhile(line => line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
            .Select(line => line.Trim()[2..]);

        var codes = Enum.GetNames<ErrorCode>().Select(JsonNamingPolicy.SnakeCaseUpper.ConvertName);

        Assert.Equal(contract, codes);
    }

    [Fact]
    public void ErrorCodes_AllHaveAnHttpStatus()
    {
        Assert.All(Enum.GetValues<ErrorCode>(), code => Assert.InRange(ErrorStatus.Of(code), 400, 500));
    }

    private static string ContractPath()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(folder.FullName, "docs")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The docs folder was not found.");
        }

        return Path.Combine(folder.FullName, "docs", "api", "openapi.yaml");
    }
}
