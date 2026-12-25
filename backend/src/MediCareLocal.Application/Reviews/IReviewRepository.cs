using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.Application.Reviews;

/// <summary>
/// Everything here takes part in the transaction of the unit of work, apart from the methods that start with Read.
/// The use case has checked that the booking belongs to the patient.
/// </summary>
public interface IReviewRepository
{
    Task<bool> IsReviewedAsync(string bookingId, CancellationToken cancellationToken);

    /// <summary>For messages.</summary>
    Task<bool> ReadIsReviewedAsync(string bookingId, CancellationToken cancellationToken);

    Task AddAsync(Review review, CancellationToken cancellationToken);

    /// <summary>Adds one rating to the totals of the doctor. The rank score is up to the use case.</summary>
    /// <returns>The new totals.</returns>
    Task<DoctorRating> AddRatingAsync(string doctorId, int rating, CancellationToken cancellationToken);

    /// <summary>Removes the text, the name and the reply from every review of the patient. The ratings stay.</summary>
    /// <remarks>It marks the reviews, so that <see cref="SaveReplyAsync"/> refuses a reply from then on.</remarks>
    /// <returns>The ids of the reviews that were not marked before.</returns>
    Task<IReadOnlyList<string>> RemoveTextsAsync(string patientId, CancellationToken cancellationToken);

    /// <summary>Only for a review of the doctor or the clinic that calls.</summary>
    /// <returns>The review with the reply, or nothing when it is not there or the patient has withdrawn the consent.</returns>
    Task<Review?> SaveReplyAsync(string reviewId, ReviewReply reply, CancellationToken cancellationToken);

    /// <summary>If there is such a review of the doctor or the clinic that calls.</summary>
    Task<bool> ReadIsOwnAsync(string reviewId, CancellationToken cancellationToken);

    /// <summary>
    /// Hides a review that is visible, or shows one that is hidden, in one conditional update. Only for a review of
    /// the doctor or the clinic that calls.
    /// </summary>
    /// <param name="reviewId">Of the review.</param>
    /// <param name="visible">What it should be.</param>
    /// <param name="by">The login that hides it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The id of the doctor, or nothing when the review is not there or already is like this.</returns>
    Task<string?> SetVisibleAsync(string reviewId, bool visible, string by, CancellationToken cancellationToken);

    /// <summary>Uses one hide of the doctor and counts one more hidden review, in one update with the limit as its condition.</summary>
    /// <returns>How many hides are used now, or nothing when there is none left.</returns>
    Task<int?> UseHideAsync(string doctorId, int limit, CancellationToken cancellationToken);

    /// <summary>Counts one hidden review less. The hide stays used.</summary>
    /// <returns>How many hides are used.</returns>
    Task<int> CountShownAsync(string doctorId, CancellationToken cancellationToken);

    /// <summary>How many hides the doctor of a review has used. Only for a review of the doctor or the clinic that calls.</summary>
    /// <returns>Nothing when the review is not there.</returns>
    Task<int?> ReadHidesUsedAsync(string reviewId, CancellationToken cancellationToken);

    /// <summary>
    /// The visible reviews of a doctor for everyone, the newest first. The use case has checked that the doctor is public.
    /// </summary>
    /// <param name="doctorId">Of the doctor.</param>
    /// <param name="after">The last review of the page before, also when it is hidden by now.</param>
    /// <param name="most">Not more than this.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Nothing when <paramref name="after"/> is not a review of the doctor.</returns>
    Task<IReadOnlyList<Review>?> ReadPublicPageAsync(string doctorId, string? after, int most, CancellationToken cancellationToken);

    /// <summary>The reviews of the doctor or the clinic that calls, also hidden ones, the newest first.</summary>
    /// <returns>Nothing when <paramref name="after"/> is not one of them.</returns>
    Task<IReadOnlyList<OwnReview>?> ReadOwnPageAsync(string? after, int most, CancellationToken cancellationToken);
}

/// <summary>A review as the doctor and the clinic see it.</summary>
/// <param name="Review">Also when it is hidden.</param>
/// <param name="DoctorName">A clinic has more than one doctor.</param>
/// <param name="HidesUsed">Of this doctor, in all clinics together.</param>
/// <param name="CanReply">False when the patient has withdrawn the consent.</param>
public sealed record OwnReview(Review Review, string DoctorName, int HidesUsed, bool CanReply);
