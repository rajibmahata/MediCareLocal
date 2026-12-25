using MediCareLocal.Application.Results;
using MediCareLocal.Application.Settings;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Reviews;

/// <param name="ReviewId">A review of the doctor or the clinic that calls.</param>
/// <param name="Visible">False to hide it.</param>
public sealed record SetReviewVisibility(string ReviewId, bool Visible);

/// <param name="Visible">What the review is now.</param>
/// <param name="HidesUsed">Of the doctor, in all clinics together.</param>
/// <param name="HideLimit">For each doctor.</param>
public sealed record ReviewVisibility(bool Visible, int HidesUsed, int HideLimit);

/// <summary>
/// Hides a review or shows it again. A hide counts for good, also after the review is shown again (FR-REV-4). The
/// rating and the rank score stay as they are (BR-8).
/// </summary>
public sealed class SetReviewVisibilityHandler(IUnitOfWork unitOfWork, IReviewRepository reviews, ISettings settings, ICaller caller)
{
    private static readonly Error NoHideLeft = new(ErrorCode.HideLimitReached, "This doctor has no hide left.");

    // Never leaves this class.
    private static readonly Error NothingToChange = new(ErrorCode.NotFound, "The review is not there, or already is like this.");

    public async Task<Result<ReviewVisibility>> HandleAsync(SetReviewVisibility command, CancellationToken cancellationToken)
    {
        var by = caller.Actor.Id ?? throw new InvalidOperationException("Only a doctor or a clinic hides a review.");
        var limit = (await settings.ReadAsync(cancellationToken)).HideLimit;
        var changed = await unitOfWork.RunAsync(
            (transaction, cancel) => SetAsync(transaction, command, by, limit, cancel), cancellationToken);
        if (changed.IsSuccess || changed.Error != NothingToChange)
        {
            return changed;
        }

        // A second tap on the same button is fine, and uses no hide.
        return await reviews.ReadHidesUsedAsync(command.ReviewId, cancellationToken) is { } used
            ? new ReviewVisibility(command.Visible, used, limit)
            : ReviewErrors.NotFound;
    }

    private async Task<Result<ReviewVisibility>> SetAsync(
        ITransaction transaction, SetReviewVisibility command, string by, int limit, CancellationToken cancellationToken)
    {
        if (await reviews.SetVisibleAsync(command.ReviewId, command.Visible, by, cancellationToken) is not { } doctorId)
        {
            return NothingToChange;
        }

        if (command.Visible)
        {
            var stillUsed = await reviews.CountShownAsync(doctorId, cancellationToken);
            transaction.Audit(new AuditEntry("REVIEW_SHOWN", "review", command.ReviewId, "visible", "hiddenAt", "hiddenBy"));
            transaction.Audit(new AuditEntry("DOCTOR_REVIEW_SHOWN", "doctor", doctorId, "hiddenReviewCount"));
            return new ReviewVisibility(Visible: true, stillUsed, limit);
        }

        // An error takes the change of the review back too.
        if (await reviews.UseHideAsync(doctorId, limit, cancellationToken) is not { } used)
        {
            return NoHideLeft;
        }

        transaction.Audit(new AuditEntry("REVIEW_HIDDEN", "review", command.ReviewId, "visible", "hiddenAt", "hiddenBy"));
        transaction.Audit(new AuditEntry("DOCTOR_HIDE_USED", "doctor", doctorId, "hideActionsUsed", "hiddenReviewCount"));
        return new ReviewVisibility(Visible: false, used, limit);
    }
}
