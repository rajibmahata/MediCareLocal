using System.ComponentModel.DataAnnotations;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Reviews;

/// <summary>What patients say about their visits, and what the doctor and the clinic do with it. Nobody can delete a review.</summary>
[ApiController]
[Route("api/v1")]
[Tags("reviews")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReviewController : ControllerBase
{
    private const int DefaultLimit = 20;
    private const int MostAtOnce = 50;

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

    [HttpGet("public/doctors/{slug}/reviews", Name = "listPublicReviews")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    [ProducesResponseType<PublicReviewPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicReviewPageResponse>> ListPublic(
        string slug,
        [FromServices] ListPublicReviewsHandler handler,
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery, Range(1, MostAtOnce)] int limit = DefaultLimit)
    {
        var result = await handler.HandleAsync(slug, cursor, limit, cancellationToken);
        return result.IsSuccess ? PublicReviewPageResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpGet("reviews", Name = "listOwnReviews")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [ProducesResponseType<OwnReviewPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OwnReviewPageResponse>> ListOwn(
        [FromServices] ListOwnReviewsHandler handler,
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery, Range(1, MostAtOnce)] int limit = DefaultLimit)
    {
        var result = await handler.HandleAsync(cursor, limit, cancellationToken);
        return result.IsSuccess ? OwnReviewPageResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpPut("reviews/{reviewId}/reply", Name = "replyToReview")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [ProducesResponseType<ReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ReviewResponse>> Reply(
        string reviewId, ReplyToReviewRequest request, [FromServices] ReplyToReviewHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ReplyToReview(reviewId, request.Text), cancellationToken);
        return result.IsSuccess ? ReviewResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpPut("reviews/{reviewId}/visibility", Name = "setReviewVisibility")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [ProducesResponseType<ReviewVisibilityResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReviewVisibilityResponse>> SetVisibility(
        string reviewId,
        SetReviewVisibilityRequest request,
        [FromServices] SetReviewVisibilityHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SetReviewVisibility(reviewId, request.Visible), cancellationToken);
        return result.IsSuccess ? ReviewVisibilityResponse.From(result.Value) : new ErrorResult(result.Error);
    }
}
