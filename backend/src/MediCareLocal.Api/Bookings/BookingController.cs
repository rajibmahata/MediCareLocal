using System.ComponentModel.DataAnnotations;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Bookings;

/// <summary>The bookings of the patient who is logged in.</summary>
[ApiController]
[Route("api/v1/bookings")]
[Tags("bookings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingController : ControllerBase
{
    private const int DefaultLimit = 20;
    private const int MostAtOnce = 50;

    [HttpGet(Name = "listMyBookings")]
    [Authorize(Policies.Patient)]
    [ProducesResponseType<BookingPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<BookingPageResponse>> List(
        [FromServices] ListMyBookingsHandler handler,
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery, Range(1, MostAtOnce)] int limit = DefaultLimit)
    {
        var result = await handler.HandleAsync(cursor, limit, cancellationToken);
        return result.IsSuccess ? BookingPageResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpPost(Name = "confirmBooking")]
    [Authorize(Policies.Patient)]
    [EnableRateLimiting(RateLimitPolicies.Booking)]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status410Gone)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<BookingResponse>> Confirm(
        [FromHeader(Name = "Idempotency-Key"), BindRequired] Guid idempotencyKey,
        ConfirmBookingRequest request,
        [FromServices] ConfirmBookingHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(idempotencyKey), cancellationToken);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, BookingResponse.From(result.Value))
            : new ErrorResult(result.Error);
    }
}
