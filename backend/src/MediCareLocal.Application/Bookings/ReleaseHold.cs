using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// Gives a slot back before the hold ends. The token is the only proof, because a hold needs no login. A wrong or
/// old token gets the same answer, and changes nothing.
/// </summary>
public sealed class ReleaseHoldHandler(IUnitOfWork unitOfWork, ISlotRepository slots, ISecrets secrets)
{
    public Task<Result> HandleAsync(string slotId, string token, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync(
            (transaction, cancel) => ReleaseAsync(transaction, slotId, secrets.Hash(HoldSecrets.Token, token), cancel), cancellationToken);

    private async Task<Result> ReleaseAsync(
        ITransaction transaction, string slotId, string tokenHash, CancellationToken cancellationToken)
    {
        if (!await slots.HasOwnerAsync(slotId, tokenHash, cancellationToken))
        {
            return Result.Success();
        }

        await slots.RemoveOwnersAsync(slotId, tokenHash, cancellationToken);
        transaction.Audit(await slots.ReleaseAsync(slotId, tokenHash, cancellationToken)
            ? new AuditEntry("HOLD_RELEASED", "slot", slotId, "status")
            : new AuditEntry("HOLD_OWNER_REMOVED", "slot", slotId));
        return Result.Success();
    }
}
