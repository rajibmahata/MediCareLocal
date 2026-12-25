using System.Text.Json.Serialization;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.Api.Reviews;

/// <summary>A field that is not here is refused, so that no note about health gets in.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubmitReviewRequest([property: JsonRequired] int Rating, string? Text = null);

public sealed record ReviewReplyResponse(string Text, DateTime At);

/// <param name="Id">The id of the review.</param>
/// <param name="Rating">1 to 5.</param>
/// <param name="Text">Plain text. It may look like HTML, so a page must escape it.</param>
/// <param name="Author">Such as Meena D. Empty when the patient has withdrawn the consent.</param>
/// <param name="CreatedAt">In UTC.</param>
/// <param name="Visible">False when the doctor or the clinic hides it.</param>
/// <param name="Reply">Of the doctor or the clinic. It comes with REV-02.</param>
public sealed record ReviewResponse(
    string Id, int Rating, string Text, string Author, DateTime CreatedAt, bool Visible, ReviewReplyResponse? Reply)
{
    internal static ReviewResponse From(Review review) => new(
        review.Id, review.Rating, review.Text ?? "", review.AuthorDisplayName ?? "", review.CreatedAt, review.Visible, Reply: null);
}
