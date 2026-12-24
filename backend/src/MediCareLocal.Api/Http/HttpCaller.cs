using System.Diagnostics;
using System.Security.Claims;
using MediCareLocal.Application.Access;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Auth;

namespace MediCareLocal.Api.Http;

/// <summary>The person behind the current request, as the access token says. Without a valid token it is anonymous.</summary>
internal sealed class HttpCaller(IHttpContextAccessor accessor) : ICaller
{
    private static readonly string PatientRole = AccessTokens.NameOf(UserRole.Patient);

    public Actor Actor => Context.User.Identity is { IsAuthenticated: true } identity
        ? new Actor(
            Context.User.IsInRole(PatientRole) ? ActorType.Patient : ActorType.Staff,
            identity.Name ?? throw new InvalidOperationException("The access token has no subject."))
        : Actor.Anonymous;

    public Tenant Tenant => RoleOf(Context.User) switch
    {
        UserRole.Patient => Tenant.OfPatient(Context.User.Identity?.Name),
        UserRole.Doctor => Tenant.OfDoctor(Context.User.FindFirstValue(AccessTokens.DoctorClaim)),
        UserRole.ClinicAdmin or UserRole.FrontDesk => Tenant.OfClinic(Context.User.FindFirstValue(AccessTokens.ClinicClaim)),
        UserRole.Admin or UserRole.RootAdmin => Tenant.Platform,
        _ => Tenant.None,
    };

    public string TraceId => TraceIdOf(Context);

    private HttpContext Context => accessor.HttpContext ?? throw new InvalidOperationException("There is no request.");

    /// <summary>The same id that the logs have in <c>@tr</c>.</summary>
    public static string TraceIdOf(HttpContext context) =>
        Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;

    private static UserRole? RoleOf(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
            ? Enum.GetValues<UserRole>().Cast<UserRole?>().FirstOrDefault(role => user.IsInRole(AccessTokens.NameOf(role!.Value)))
            : null;
}
