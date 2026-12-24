using Microsoft.AspNetCore.Diagnostics;

namespace MediCareLocal.Api.Errors;

/// <summary>Answers when code throws. The details go to the log only, and the trace id links the two.</summary>
internal sealed partial class UnexpectedErrorHandler(ILogger<UnexpectedErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The web server refuses a request with this one, for example when the body is too large.
        var status = (exception as BadHttpRequestException)?.StatusCode ?? StatusCodes.Status500InternalServerError;
        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnexpected(exception);
        }

        await ErrorResponse.WriteAsync(httpContext, ErrorStatus.ToError(status), status);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error")]
    private partial void LogUnexpected(Exception exception);
}
