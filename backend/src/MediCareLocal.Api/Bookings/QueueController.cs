using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Application.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Bookings;

/// <summary>The day at the clinic: who comes to a session, and how far each visit is.</summary>
[ApiController]
[Route("api/v1")]
[Tags("bookings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class QueueController : ControllerBase
{
    [HttpGet("sessions/{sessionId}/queue", Name = "getQueue")]
    [Authorize(Policies.DoctorOrClinicStaff)]
    [ProducesResponseType<QueueItemResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QueueItemResponse[]>> Get(
        string sessionId, [FromServices] IQueueRepository queue, CancellationToken cancellationToken) =>
        await queue.ReadQueueAsync(sessionId, cancellationToken) is { } entries
            ? entries.Select(QueueItemResponse.From).ToArray()
            : NotFound();

    [HttpPost("bookings/{bookingId}/status", Name = "changeBookingStatus")]
    [Authorize(Policies.ClinicStaff)]
    [ProducesResponseType<QueueItemResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<QueueItemResponse>> ChangeStatus(
        string bookingId,
        ChangeBookingStatusRequest request,
        [FromServices] ChangeBookingStatusHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(bookingId), cancellationToken);
        return result.IsSuccess ? QueueItemResponse.From(result.Value) : new ErrorResult(result.Error);
    }
}
