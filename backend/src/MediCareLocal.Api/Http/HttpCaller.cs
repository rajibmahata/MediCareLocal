using System.Diagnostics;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Api.Http;

/// <summary>The person behind the current request. Everyone is anonymous until login exists (AUTH-01).</summary>
internal sealed class HttpCaller(IHttpContextAccessor accessor) : ICaller
{
    public Actor Actor => Actor.Anonymous;

    public string TraceId => TraceIdOf(accessor.HttpContext ?? throw new InvalidOperationException("There is no request."));

    /// <summary>The same id that the logs have in <c>@tr</c>.</summary>
    public static string TraceIdOf(HttpContext context) =>
        Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;
}
