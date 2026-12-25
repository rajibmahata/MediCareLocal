using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.Application.Reviews;

/// <param name="Items">The newest first.</param>
/// <param name="HiddenCount">How many reviews of the doctor are hidden. They count in the rating.</param>
/// <param name="NextCursor">To ask for the next page. Empty on the last page.</param>
public sealed record PublicReviewPage(IReadOnlyList<Review> Items, int HiddenCount, string? NextCursor);

/// <summary>The visible reviews of a doctor who is public.</summary>
public sealed class ListPublicReviewsHandler(IPublicListing listing, IReviewRepository reviews)
{
    public async Task<Result<PublicReviewPage>> HandleAsync(
        string slug, string? cursor, int limit, CancellationToken cancellationToken)
    {
        if (await listing.FindDoctorAsync(slug, cancellationToken) is not { } doctor)
        {
            return DoctorErrors.NotFound;
        }

        // One more than asked for tells if there is a next page.
        if (await reviews.ReadPublicPageAsync(doctor.Id, cursor, limit + 1, cancellationToken) is not { } found)
        {
            return ReviewErrors.BadCursor;
        }

        return new PublicReviewPage(
            [.. found.Take(limit)], doctor.HiddenReviewCount, found.Count > limit ? found[limit - 1].Id : null);
    }
}
