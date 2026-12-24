using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

public sealed record RequestPasswordReset(string Email);

internal sealed class RequestPasswordResetValidator : AbstractValidator<RequestPasswordReset>
{
    public RequestPasswordResetValidator() => RuleFor(request => request.Email).MustBeEmail();
}

/// <summary>
/// Sends a link for a new password. An unknown email goes through exactly the same steps, and only
/// the worker finds out that there is nobody to write to.
/// </summary>
public sealed class RequestPasswordResetHandler(
    IUnitOfWork unitOfWork,
    IStaffUserRepository staff,
    IStaffLinkRepository links,
    IOtpRepository sendLimits,
    ISecrets secrets,
    TimeProvider time)
{
    public const string RequestedEvent = "PASSWORD_RESET_REQUESTED";

    private static readonly RequestPasswordResetValidator Validator = new();

    public async Task<Result> HandleAsync(RequestPasswordReset request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => SaveAsync(transaction, StaffEmail.Normalize(request.Email), cancel), cancellationToken);
    }

    private async Task<Result> SaveAsync(ITransaction transaction, string email, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var limit = await sendLimits.GetSendLimitAsync(secrets.Hash(StaffSecrets.ResetEmail, email), cancellationToken);
        if (!limit.TrySend(now, out var wait))
        {
            return new Error(ErrorCode.RateLimited, "Too many links for this email.") { RetryAfter = wait };
        }

        var user = await staff.FindByEmailAsync(email, cancellationToken);
        var link = StaffLink.ForPasswordReset(EntityId.New(), user?.Id, now);
        await sendLimits.SaveSendLimitAsync(limit, cancellationToken);
        await links.AddAsync(link, cancellationToken);
        transaction.Audit(new AuditEntry(RequestedEvent, "staffLink", link.Id));
        transaction.Publish(new OutboxEvent(RequestedEvent, (StaffInvitations.LinkId, link.Id)));
        return Result.Success();
    }
}
