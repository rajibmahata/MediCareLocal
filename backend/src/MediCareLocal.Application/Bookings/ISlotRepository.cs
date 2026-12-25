using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <summary>Changes of one slot. Every condition is in the same command as its change. All of it takes part in the unit of work.</summary>
public interface ISlotRepository
{
    /// <summary>
    /// Holds the slot when it is free and has not started. An expired hold counts as free.
    /// </summary>
    /// <returns>False when it is taken or does not exist.</returns>
    Task<bool> HoldAsync(NewHold hold, CancellationToken cancellationToken);

    /// <summary>The doctor is verified, the clinic is active, and the doctor works there.</summary>
    Task<bool> IsPublicAsync(string slotId, CancellationToken cancellationToken);

    /// <summary>Notes that this person holds a slot. After a refusal, the unit of work must end with an error.</summary>
    /// <param name="ownerHash">The hash of the device or the patient.</param>
    /// <param name="hold">What the person holds.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False when the person has another hold that has not expired.</returns>
    Task<bool> AddOwnerAsync(string ownerHash, NewHold hold, CancellationToken cancellationToken);

    /// <summary>Is there still a record of who holds this slot with this token?</summary>
    Task<bool> HasOwnerAsync(string slotId, string tokenHash, CancellationToken cancellationToken);

    /// <summary>Forgets who holds the slot, so that they can hold another one.</summary>
    Task RemoveOwnersAsync(string slotId, string tokenHash, CancellationToken cancellationToken);

    /// <summary>Opens the slot when it is still held with this token.</summary>
    /// <returns>False when somebody else has it by now, or it is booked or blocked.</returns>
    Task<bool> ReleaseAsync(string slotId, string tokenHash, CancellationToken cancellationToken);

    /// <summary>Gives the slot to a booking, when it is held with this token, the hold has not expired and the visit has not started.</summary>
    /// <returns>Null when one of that is not so. <see cref="WhyNotBookedAsync"/> says which.</returns>
    Task<BookedSlot?> BookAsync(string slotId, string tokenHash, string bookingId, DateTime now, CancellationToken cancellationToken);

    /// <summary>The reason why <see cref="BookAsync"/> found nothing.</summary>
    Task<HoldProblem> WhyNotBookedAsync(string slotId, string tokenHash, DateTime now, CancellationToken cancellationToken);

    /// <summary>Opens the slot when it still belongs to this booking. A blocked slot stays blocked.</summary>
    /// <returns>False when it does not.</returns>
    Task<bool> FreeBookedAsync(string slotId, string bookingId, CancellationToken cancellationToken);

    /// <summary>Opens slots with an expired hold.</summary>
    /// <param name="now">Holds that end after this stay.</param>
    /// <param name="most">Not more than this many.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The ids of the slots.</returns>
    Task<IReadOnlyList<string>> FreeExpiredAsync(DateTime now, int most, CancellationToken cancellationToken);
}

public enum HoldProblem
{
    /// <summary>The slot is not held with this token, or does not exist.</summary>
    Invalid,

    Expired,

    /// <summary>The hold is good, but the visit has started since.</summary>
    Started,
}

public sealed record NewHold(string SlotId, string TokenHash, DateTime HeldAt, DateTime ExpiresAt);
