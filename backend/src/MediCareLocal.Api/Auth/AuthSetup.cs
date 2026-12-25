using System.Security.Claims;
using MediCareLocal.Api.Notifications;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Api.Auth;

internal static class AuthSetup
{
    public static IServiceCollection AddAccessControl(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.IncludeErrorDetails = false;
                bearer.TokenValidationParameters = AccessTokens.Rules(jwt.Value);
            });

        var policies = services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Authenticated, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(Policies.ProviderSignature, policy => policy.AddRequirements(new ProviderSignature()));
        services.AddSingleton<IAuthorizationHandler, ProviderSignatureHandler>();
        foreach (var (name, roles) in Policies.Roles)
        {
            policies.AddPolicy(name, policy => policy.RequireRole(roles.Select(AccessTokens.NameOf)));
        }

        foreach (var permission in AdminPermissions.All)
        {
            policies.AddPolicy(permission, policy => policy.RequireAssertion(context => MayAdmin(context.User, permission)));
        }

        policies
            // An endpoint that forgot its policy, or has [Authorize] without a name, is closed to everyone.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAssertion(IsNoEndpoint).Build())
            .SetDefaultPolicy(new AuthorizationPolicyBuilder().RequireAssertion(_ => false).Build());
        return services;
    }

    // The root admin has every permission without a list.
    private static bool MayAdmin(ClaimsPrincipal user, string permission) =>
        user.IsInRole(AccessTokens.NameOf(UserRole.RootAdmin))
        || (user.IsInRole(AccessTokens.NameOf(UserRole.Admin)) && user.HasClaim(AccessTokens.PermissionClaim, permission));

    // An address or method that does not exist has no route, and it keeps its 404 or 405.
    private static bool IsNoEndpoint(AuthorizationHandlerContext context) =>
        context.Resource is HttpContext http && http.GetEndpoint() is not RouteEndpoint;
}
