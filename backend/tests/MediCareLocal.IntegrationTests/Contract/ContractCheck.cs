using Microsoft.OpenApi;

namespace MediCareLocal.IntegrationTests.Contract;

internal static class ContractCheck
{
    public const string Prefix = "/api/v1";

    /// <summary>
    /// Every difference between the contract and the API, in words. Operations in <paramref name="notBuiltYet"/>
    /// may be missing from the API. Nothing else may, and an operation that exists must leave that list.
    /// </summary>
    public static string[] Differences(OpenApiDocument contract, OpenApiDocument api, IReadOnlyCollection<string> notBuiltYet)
    {
        var promised = ContractFacts.Read(contract);
        var real = ContractFacts.Read(api, Prefix);

        return
        [
            .. real.Keys.Except(promised.Keys).Select(o => $"{o}: in the API, not in openapi.yaml"),
            .. promised.Keys.Except(real.Keys).Except(notBuiltYet).Select(o => $"{o}: in openapi.yaml, not in the API"),
            .. notBuiltYet.Intersect(real.Keys).Select(o => $"{o}: built, so remove it from not-built-yet.txt"),
            .. notBuiltYet.Except(promised.Keys).Select(o => $"{o}: in not-built-yet.txt, not in openapi.yaml"),
            .. promised.Keys.Intersect(real.Keys).SelectMany(o =>
                promised[o].Except(real[o]).Select(fact => $"{o}: only in openapi.yaml: {fact}")
                    .Concat(real[o].Except(promised[o]).Select(fact => $"{o}: only in the API: {fact}"))),
        ];
    }
}
