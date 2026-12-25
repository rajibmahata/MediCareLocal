using FluentValidation;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Search;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.Application.Reviews;

/// <param name="BookingId">A visit of the patient who calls.</param>
/// <param name="Rating">1 to 5.</param>
/// <param name="Text">Plain text. Empty for only a rating.</param>
public sealed record SubmitReview(string BookingId, int Rating, string? Text);

internal sealed class SubmitReviewValidator : AbstractValidator<SubmitReview>
{
    private const int LongestText = 1_000;

    public SubmitReviewValidator()
    {
        RuleFor(review => review.Rating).InclusiveBetween(1, 5).WithMessage("1 to 5.");
        RuleFor(review => review.Text).Must(text => text is null || text.Trim().Length <= LongestText)
            .WithMessage($"Up to {LongestText} characters.");
    }
}

/// <summary>A patient reviews a visit. The review, the totals of the doctor and the message are saved together, or not at all.</summary>
public sealed class SubmitReviewHandler(
    IUnitOfWork unitOfWork,
    IBookingRepository bookings,
    IPatientRepository patients,
    IConsentRepository consents,
    IReviewRepository reviews,
    IRankingRepository ranking,
    ICaller caller,
    TimeProvider time)
{
    private static readonly SubmitReviewValidator Validator = new();

    private static readonly Error NotFound = new(ErrorCode.NotFound, "Not found.");
    private static readonly Error NotActive = new(ErrorCode.Forbidden, "The account of this patient is not active.");
    private static readonly Error NoConsent = new(ErrorCode.ConsentRequired, "This needs the consent public_review.");
    private static readonly Error NotAllowed = new(ErrorCode.ReviewNotAllowed, "Only a visit of the last 30 days that is done can be reviewed.");
    private static readonly Error Reviewed = new(ErrorCode.ReviewNotAllowed, "This visit has a review.");

    public async Task<Result<Review>> HandleAsync(SubmitReview command, CancellationToken cancellationToken)
    {
        var patientId = caller.Tenant.PatientId ?? throw new InvalidOperationException("Only a patient can write a review.");
        return Validator.Validate(command) is { IsValid: false } invalid
            ? invalid.ToError()
            : await unitOfWork.RunAsync(
                (transaction, cancel) => SubmitAsync(transaction, patientId, command, cancel), cancellationToken);
    }

    private async Task<Result<Review>> SubmitAsync(
        ITransaction transaction, string patientId, SubmitReview command, CancellationToken cancellationToken)
    {
        if (await bookings.FindOwnAsync(command.BookingId, cancellationToken) is not { } booking)
        {
            return NotFound;
        }

        if (await patients.FindAsync(patientId, cancellationToken) is not { Status: PatientStatus.Active } patient)
        {
            return NotActive;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!booking.IsInReviewTime(now))
        {
            return NotAllowed;
        }

        if (await reviews.IsReviewedAsync(booking.Id, cancellationToken))
        {
            return Reviewed;
        }

        var granted = await consents.FindGrantedAsync(ConsentSubject.Patient, patientId, cancellationToken);
        if (!granted.Any(consent => consent.Purpose == ConsentPurposes.PublicReview))
        {
            return NoConsent;
        }

        // A withdrawal of the consent and a second review also write the patient. So one of the two runs again, and
        // what was read above is still true.
        await patients.SaveAsync(patient, cancellationToken);

        var text = string.IsNullOrWhiteSpace(command.Text) ? null : command.Text.Trim();
        var review = new Review(
            EntityId.New(),
            booking.Id,
            patientId,
            booking.Slot.DoctorId,
            booking.Slot.ClinicId,
            command.Rating,
            text,
            ReviewAuthor.DisplayNameOf(patient.Name),
            Visible: true,
            now);
        await reviews.AddAsync(review, cancellationToken);

        // The other doctors follow the new average of the platform with the next run of the worker.
        var rating = await reviews.AddRatingAsync(review.DoctorId, review.Rating, cancellationToken);
        var average = await ranking.ReadPlatformAverageAsync(cancellationToken);
        await ranking.SaveAsync(new Dictionary<string, double> { [review.DoctorId] = rating.Score(average) }, cancellationToken);
        transaction.Audit(new AuditEntry("REVIEW_POSTED", "review", review.Id, "rating", "text", "authorDisplayName", "visible"));
        transaction.Audit(new AuditEntry("DOCTOR_RATED", "doctor", review.DoctorId, "ratingSum", "ratingCount", "rankScore"));
        transaction.Publish(ReviewEvents.Posted(booking.Id));
        return review;
    }
}
