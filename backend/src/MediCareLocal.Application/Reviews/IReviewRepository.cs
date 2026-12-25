using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.Application.Reviews;

/// <summary>
/// Everything here takes part in the transaction of the unit of work, apart from <see cref="ReadIsReviewedAsync"/>.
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

    /// <summary>Removes the text and the name from every review of the patient. The ratings stay.</summary>
    /// <returns>The ids of the reviews that had one.</returns>
    Task<IReadOnlyList<string>> RemoveTextsAsync(string patientId, CancellationToken cancellationToken);
}
