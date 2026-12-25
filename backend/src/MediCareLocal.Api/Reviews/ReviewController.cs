using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Application.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Reviews;

/// <summary>What patients say about their visits.</summary>
[ApiController]
[Route("api/v1")]
[Tags("reviews")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReviewController : ControllerBase
{
    [HttpPost("bookings/{bookingId}/review", Name = "submitReview")]
    [Authorize(Policies.Patient)]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ReviewResponse>> Submit(
        string bookingId, SubmitReviewRequest request, [FromServices] SubmitReviewHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SubmitReview(bookingId, request.Rating, request.Text), cancellationToken);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, ReviewResponse.From(result.Value))
            : new ErrorResult(result.Error);
    }
}
