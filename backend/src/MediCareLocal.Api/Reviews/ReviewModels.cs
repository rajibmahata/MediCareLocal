using System.Text.Json.Serialization;
using MediCareLocal.Application.Reviews;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.Api.Reviews;

/// <summary>A field that is not here is refused, so that no note about health gets in.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubmitReviewRequest([property: JsonRequired] int Rating, string? Text = null);

/// <summary>The text is public. The screen asks for no names of patients and no medical details.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReplyToReviewRequest([property: JsonRequired] string Text);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SetReviewVisibilityRequest([property: JsonRequired] bool Visible);

public sealed record ReviewReplyResponse(string Text, DateTime At);

/// <param name="Id">The id of the review.</param>
/// <param name="Rating">1 to 5.</param>
/// <param name="Text">Plain text. It may look like HTML, so a page must escape it.</param>
/// <param name="Author">Such as Meena D. Empty when the patient has withdrawn the consent.</param>
/// <param name="CreatedAt">In UTC.</param>
/// <param name="Visible">False when the doctor or the clinic hides it.</param>
/// <param name="Reply">Of the doctor or the clinic. Plain text, so a page must escape it too.</param>
public record ReviewResponse(
    string Id, int Rating, string Text, string Author, DateTime CreatedAt, bool Visible, ReviewReplyResponse? Reply)
{
    internal static ReviewResponse From(Review review) => new(
        review.Id,
        review.Rating,
        review.Text ?? "",
        review.AuthorDisplayName ?? "",
        review.CreatedAt,
        review.Visible,
        review.Reply is { } reply ? new ReviewReplyResponse(reply.Text, reply.At) : null);
}

/// <summary>For the doctor and the clinic. A clinic has more than one doctor, so each review names its own.</summary>
public sealed record OwnReviewResponse : ReviewResponse
{
    private OwnReviewResponse(ReviewResponse review)
        : base(review)
    {
    }

    public required string DoctorId { get; init; }

    public required string DoctorName { get; init; }

    public required int HidesUsed { get; init; }

    public required bool CanReply { get; init; }

    internal static OwnReviewResponse From(OwnReview own) => new(From(own.Review))
    {
        DoctorId = own.Review.DoctorId,
        DoctorName = own.DoctorName,
        HidesUsed = own.HidesUsed,
        CanReply = own.CanReply,
    };
}

public sealed record PublicReviewPageResponse(ReviewResponse[] Items, int HiddenCount, string? NextCursor)
{
    internal static PublicReviewPageResponse From(PublicReviewPage page) =>
        new([.. page.Items.Select(ReviewResponse.From)], page.HiddenCount, page.NextCursor);
}

public sealed record OwnReviewPageResponse(OwnReviewResponse[] Items, int HideLimit, string? NextCursor)
{
    internal static OwnReviewPageResponse From(OwnReviewPage page) =>
        new([.. page.Items.Select(OwnReviewResponse.From)], page.HideLimit, page.NextCursor);
}

public sealed record ReviewVisibilityResponse(bool Visible, int HidesUsed, int HideLimit)
{
    internal static ReviewVisibilityResponse From(ReviewVisibility now) => new(now.Visible, now.HidesUsed, now.HideLimit);
}
