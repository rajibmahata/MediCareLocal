namespace MediCareLocal.IntegrationTests.Access;

public sealed class EndpointAccessTests(SharedDependencies shared)
{
    [Fact]
    public async Task EveryEndpoint_NamesOnePolicyOrIsOpenOnPurpose()
    {
        await using var api = new ApiFactory(shared.Settings);

        Assert.Empty(EndpointAccess.WithoutPolicy(api));
    }

    [Fact]
    public async Task EveryTenantEndpoint_HasATenantCase()
    {
        await using var api = new ApiFactory(shared.Settings);

        // Something missing here? Add a TenantCase for the endpoint to TenantCases.All.
        Assert.Equal(
            EndpointAccess.OfTenants(api).Except(TenantCases.Exempt.Keys).Order(),
            TenantCases.All.Select(tenantCase => tenantCase.Operation).Distinct().Order());
    }

    [Fact]
    public async Task Check_FindsEveryWrongPolicy()
    {
        await using var api = new ApiFactory(shared.Settings) { WithTestControllers = true };

        Assert.Equal(
            ["GET /access/forgotten", "GET /access/unnamed", "GET /tenant-probe/open-by-mistake", "GET /tenant-probe/unknown-policy"],
            EndpointAccess.WithoutPolicy(api).Order());
    }

    [Fact]
    public async Task Check_FindsTheEndpointsOfTenants()
    {
        await using var api = new ApiFactory(shared.Settings) { WithTestControllers = true };

        var found = EndpointAccess.OfTenants(api);

        Assert.Contains("probeGet", found);
        Assert.Contains("GET /access/patient", found);
        Assert.Contains("GET /access/authenticated", found);
        Assert.DoesNotContain("GET /access/rootAdmin", found);
        Assert.DoesNotContain("GET /access/admin.audit", found);
        Assert.DoesNotContain("GET /access/public", found);
    }
}
