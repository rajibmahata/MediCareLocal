using MediCareLocal.Api.Auth;
using MediCareLocal.Domain.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.IntegrationTests.Access;

/// <summary>Reads from the running API which policy each endpoint has.</summary>
internal static class EndpointAccess
{
    // The admin policies reach the data of everyone on purpose. All others reach the data of one owner.
    private static readonly string[] TenantPolicies = [.. Policies.Roles.Keys.Except([Policies.RootAdmin]), Policies.Authenticated];

    private static readonly string[] KnownPolicies = [.. Policies.Roles.Keys, .. AdminPermissions.All, Policies.Authenticated, Policies.ProviderSignature];

    /// <summary>Endpoints that are neither open on purpose nor closed by exactly one known policy.</summary>
    public static string[] WithoutPolicy(WebApplicationFactory<Program> api) =>
        [.. Endpoints(api).Where(endpoint => !HasPolicy(endpoint)).Select(Describe)];

    /// <summary>The names of all endpoints that reach the data of one patient, doctor, clinic or login.</summary>
    public static string[] OfTenants(WebApplicationFactory<Program> api) =>
        [.. Endpoints(api).Where(endpoint => PolicyNames(endpoint).Intersect(TenantPolicies).Any()).Select(NameOrDescription)];

    /// <summary>The roles that the policy of this endpoint lets in.</summary>
    public static UserRole[] RolesOf(WebApplicationFactory<Program> api, string operation) =>
        OwnerOf(api, operation) == TenantOwnedBy.Login ? Enum.GetValues<UserRole>() : Policies.Roles[PolicyOf(api, operation)];

    public static TenantOwnedBy OwnerOf(WebApplicationFactory<Program> api, string operation) =>
        PolicyOf(api, operation) == Policies.Authenticated ? TenantOwnedBy.Login : TenantOwnedBy.Tenant;

    /// <summary>Whether this request has the method and the path of the endpoint.</summary>
    public static bool Fits(WebApplicationFactory<Program> api, string operation, HttpRequestMessage request)
    {
        var endpoint = Find(api, operation);
        var path = request.RequestUri!.OriginalString.Split('?')[0];
        return endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(request.Method.Method) == true
            && new TemplateMatcher(new RouteTemplate(endpoint.RoutePattern), []).TryMatch(path, []);
    }

    private static string PolicyOf(WebApplicationFactory<Program> api, string operation) =>
        Assert.Single(PolicyNames(Find(api, operation)))!;

    private static RouteEndpoint Find(WebApplicationFactory<Program> api, string operation) =>
        Assert.Single(Endpoints(api), endpoint => NameOrDescription(endpoint) == operation);

    private static IEnumerable<RouteEndpoint> Endpoints(WebApplicationFactory<Program> api) =>
        api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

    private static bool HasPolicy(RouteEndpoint endpoint)
    {
        var policies = PolicyNames(endpoint);

        // [AllowAnonymous] wins over [Authorize], so an endpoint with both looks closed and is open.
        return endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
            ? policies.Length == 0
            : policies.Length == 1 && KnownPolicies.Contains(policies[0]);
    }

    private static string?[] PolicyNames(RouteEndpoint endpoint) =>
        [.. endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)];

    private static string NameOrDescription(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ?? Describe(endpoint);

    private static string Describe(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"];
        return $"{string.Join('|', methods)} /{endpoint.RoutePattern.RawText!.TrimStart('/')}";
    }
}
