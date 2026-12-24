using System.Diagnostics;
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

    public string TraceId => TraceIdOf(Context);

    private HttpContext Context => accessor.HttpContext ?? throw new InvalidOperationException("There is no request.");

    /// <summary>The same id that the logs have in <c>@tr</c>.</summary>
    public static string TraceIdOf(HttpContext context) =>
        Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;
}
