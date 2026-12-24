using MediCareLocal.Application.Results;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Errors;

/// <summary>Returned by a controller when a use case fails: <c>return new ErrorResult(result.Error);</c></summary>
public sealed class ErrorResult(Error error, int? status = null) : ActionResult
{
    public override Task ExecuteResultAsync(ActionContext context) =>
        ErrorResponse.WriteAsync(context.HttpContext, error, status ?? ErrorStatus.Of(error.Code));
}
