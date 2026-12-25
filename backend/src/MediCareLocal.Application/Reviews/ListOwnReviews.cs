using MediCareLocal.Application.Results;
using MediCareLocal.Application.Settings;

namespace MediCareLocal.Application.Reviews;

/// <param name="Items">The newest first.</param>
/// <param name="HideLimit">For each doctor.</param>
/// <param name="NextCursor">To ask for the next page. Empty on the last page.</param>
public sealed record OwnReviewPage(IReadOnlyList<OwnReview> Items, int HideLimit, string? NextCursor);

/// <summary>The reviews of the doctor or the clinic that calls. Hidden ones are there too, or nobody could show them again.</summary>
public sealed class ListOwnReviewsHandler(IReviewRepository reviews, ISettings settings)
{
    public async Task<Result<OwnReviewPage>> HandleAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        // One more than asked for tells if there is a next page.
        if (await reviews.ReadOwnPageAsync(cursor, limit + 1, cancellationToken) is not { } found)
        {
            return ReviewErrors.BadCursor;
        }

        var hideLimit = (await settings.ReadAsync(cancellationToken)).HideLimit;
        return new OwnReviewPage(
            [.. found.Take(limit)], hideLimit, found.Count > limit ? found[limit - 1].Review.Id : null);
    }
}
