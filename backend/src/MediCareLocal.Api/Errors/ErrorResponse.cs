using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Results;

namespace MediCareLocal.Api.Errors;

/// <summary>The one shape of every error, as in the Error schema of <c>docs/api/openapi.yaml</c>.</summary>
public sealed record ErrorResponse(ErrorBody Error)
{
    internal static Task WriteAsync(HttpContext context, Error error, int status)
    {
        if (error.RetryAfter is { } wait)
        {
            context.Response.Headers.RetryAfter =
                Math.Max(1, Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        context.Response.StatusCode = status;
        var body = new ErrorBody(
            JsonNamingPolicy.SnakeCaseUpper.ConvertName(error.Code.ToString()),
            error.Message,
            HttpCaller.TraceIdOf(context),
            error.Fields);
        return context.Response.WriteAsJsonAsync(new ErrorResponse(body), context.RequestAborted);
    }
}

public sealed record ErrorBody(
    string Code,
    string Message,
    string TraceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string>? Fields);
