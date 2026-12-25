using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Bookings;

/// <summary>Keeps a slot while a person logs in and confirms. No login is needed: the token proves whose hold it is.</summary>
[ApiController]
[Route("api/v1/slots/{slotId}/hold")]
[Tags("bookings")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Hold)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HoldController : ControllerBase
{
    [HttpPost(Name = "holdSlot")]
    [ProducesResponseType<HoldResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<HoldResponse>> Hold(
        string slotId, [FromServices] HoldSlotHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new HoldSlot(slotId, DeviceCookie.Read(Request)), cancellationToken);
        if (!result.IsSuccess)
        {
            return new ErrorResult(result.Error);
        }

        var held = result.Value;
        DeviceCookie.Write(Response, held);
        return new HoldResponse(held.SlotId, held.Token, held.ExpiresAt, ServerTime: held.HeldAt);
    }

    [HttpDelete(Name = "releaseHold")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Release(
        string slotId,
        [FromHeader(Name = "X-Hold-Token"), BindRequired] string holdToken,
        [FromServices] ReleaseHoldHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(slotId, holdToken, cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }
}

public sealed record HoldResponse(string SlotId, string HoldToken, DateTime ExpiresAt, DateTime ServerTime);
