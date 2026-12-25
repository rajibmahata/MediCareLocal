using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.Application.Reviews;

/// <param name="ReviewId">A review of the doctor or the clinic that calls.</param>
/// <param name="Text">Plain text.</param>
public sealed record ReplyToReview(string ReviewId, string Text);

internal sealed class ReplyToReviewValidator : AbstractValidator<ReplyToReview>
{
    private const int LongestText = 1_000;

    public ReplyToReviewValidator()
    {
        RuleFor(reply => reply.Text).Must(text => text.Trim().Length is > 0 and <= LongestText)
            .WithMessage($"1 to {LongestText} characters.");
    }
}

/// <summary>The doctor or the clinic answers a review in public. A review has one reply, so a new one replaces it.</summary>
public sealed class ReplyToReviewHandler(IUnitOfWork unitOfWork, IReviewRepository reviews, ICaller caller, TimeProvider time)
{
    private static readonly ReplyToReviewValidator Validator = new();

    private static readonly Error Withdrawn = new(ErrorCode.ReviewNotAllowed, "The patient has withdrawn the consent, so there is no reply.");

    public async Task<Result<Review>> HandleAsync(ReplyToReview command, CancellationToken cancellationToken)
    {
        if (Validator.Validate(command) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        var by = caller.Actor.Id ?? throw new InvalidOperationException("Only a doctor or a clinic replies.");
        var reply = new ReviewReply(command.Text.Trim(), by, time.GetUtcNow().UtcDateTime);
        var saved = await unitOfWork.RunAsync<Result<Review>>(
            async (transaction, cancel) =>
            {
                if (await reviews.SaveReplyAsync(command.ReviewId, reply, cancel) is not { } review)
                {
                    return ReviewErrors.NotFound;
                }

                transaction.Audit(new AuditEntry("REVIEW_REPLIED", "review", review.Id, "reply"));
                return review;
            },
            cancellationToken);
        return !saved.IsSuccess && await reviews.ReadIsOwnAsync(command.ReviewId, cancellationToken) ? Withdrawn : saved;
    }
}
