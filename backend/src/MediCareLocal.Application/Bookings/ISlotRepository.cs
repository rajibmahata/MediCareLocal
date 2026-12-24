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

    /// <summary>Opens slots with an expired hold.</summary>
    /// <param name="now">Holds that end after this stay.</param>
    /// <param name="most">Not more than this many.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The ids of the slots.</returns>
    Task<IReadOnlyList<string>> FreeExpiredAsync(DateTime now, int most, CancellationToken cancellationToken);
}

public sealed record NewHold(string SlotId, string TokenHash, DateTime HeldAt, DateTime ExpiresAt);
