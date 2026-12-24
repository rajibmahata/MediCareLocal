using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// Opens the slots whose hold has expired. This only tidies up: a slot with an expired hold is free anyway
/// (decision D-05). Safe to run twice, and on two workers at once.
/// </summary>
public sealed class FreeExpiredHoldsHandler(IUnitOfWork unitOfWork, ISlotRepository slots, TimeProvider time)
{
    public const int MostAtOnce = 100;

    /// <returns>How many slots were opened.</returns>
    public async Task<int> HandleAsync(CancellationToken cancellationToken)
    {
        var total = 0;
        int opened;
        do
        {
            opened = (await unitOfWork.RunAsync(FreeAsync, cancellationToken)).Value;
            total += opened;
        }
        while (opened == MostAtOnce);

        return total;
    }

    private async Task<Result<int>> FreeAsync(ITransaction transaction, CancellationToken cancellationToken)
    {
        var opened = await slots.FreeExpiredAsync(time.GetUtcNow().UtcDateTime, MostAtOnce, cancellationToken);
        foreach (var slotId in opened)
        {
            transaction.Audit(new AuditEntry("HOLD_EXPIRED", "slot", slotId, "status"));
        }

        return opened.Count;
    }
}
