---
name: booking-integrity
description: Exact patterns for holding slots, confirming bookings, serial numbers, idempotency, overlap checks and the review hide limit. Load before writing or reviewing any code that changes a slot, session, booking, counter or hide count.
---

# Booking integrity

The rule: **the condition and the change are in the same database command.** Reading first and writing later is always wrong here, also inside a transaction.

## Hold a slot

```csharp
var now = time.GetUtcNow().UtcDateTime;
var f = Builders<Slot>.Filter;
var free = f.Eq(s => s.Status, SlotStatus.Open)
         | (f.Eq(s => s.Status, SlotStatus.Held) & f.Lte(s => s.HoldExpiresAt, now));

var slot = await slots.FindOneAndUpdateAsync(
    f.Eq(s => s.Id, slotId) & f.Gt(s => s.StartAt, now) & free,
    Builders<Slot>.Update
        .Set(s => s.Status, SlotStatus.Held)
        .Set(s => s.HoldTokenHash, hash)
        .Set(s => s.HoldExpiresAt, now + holdTime),
    new FindOneAndUpdateOptions<Slot> { ReturnDocument = ReturnDocument.After }, ct);

return slot is null ? Error.SlotUnavailable : Success(token, slot.HoldExpiresAt);
```

- The token has 32 random bytes from `RandomNumberGenerator`. Return it once and store only its SHA-256 hash.
- An expired hold is free **without** the sweeper. The sweeper only tidies up.
- Never put a TTL index on `slots`. It would delete the slot.
- "One active hold for a person" also needs an atomic step. Use a `holdOwners` document with the hashed device or phone as `_id`. Upsert it with the condition that the old hold has expired. A duplicate key error means that a hold is still active. Take the owner record first, and release it if the slot is not free.
- Searches and calendars use the same `free` condition. Keep it in one place.

## Confirm a booking

One transaction, in this order:
1. Look for a booking with the same `patientId` and `idempotencyKey`. If found, return it, or refuse when it is for another slot.
2. Check that the patient is ACTIVE, and write the patient. This makes two bookings of one patient collide, and also a booking and the closing of the account. So the key and the limit of upcoming bookings, which are only read, stay true.
3. Update the slot to BOOKED **where** the id matches, status is HELD, the token hash matches and the hold has not expired. No match: `HOLD_EXPIRED` or `HOLD_INVALID`.
4. Check again that the doctor is visible, and remove the hold owner.
5. Increase the serial counter with `$inc` and upsert, and read the new value.
6. Insert the booking, the outbox event and the audit record.

```csharp
using var session = await client.StartSessionAsync(cancellationToken: ct);
return await session.WithTransactionAsync((s, token) => ConfirmAsync(s, command, token), txOptions, ct);
```

- `WithTransactionAsync` **may run the function more than once.** So no message, no HTTP call and no change to outside variables inside it.
- Pass the session `s` to every operation. An operation without it runs outside the transaction and nothing warns you.
- Use write concern majority and read concern snapshot.
- Two requests with the same key at the same time: both write the patient, so one runs again and finds the booking of the other.
- Parallel first bookings can conflict on a new counter. The retry handles it, and a test must prove it.

## Cancel, reschedule and session change

- Change the booking **where** its status is one that allows it, then free the slot **where** `bookingId` is this booking. Both in one transaction.
- Reschedule needs a valid hold on the new slot first. If anything fails, the old booking stays as it was. Like confirm, it writes the patient, so it collides with other bookings of the patient.
- `BookingCancellation` is the one place that closes a booking and frees its slot. `HeldSlotBooking` is the one place that turns a hold into a booking.
- A cancelled booking keeps its serial number. Never use a number again.
- `ScheduleChanges.CancelWithBookingsAsync` is the one place that cancels sessions with bookings.
- Session change: refuse if any booking is WAITING or IN_PROGRESS. Every status change also updates `queueVersion` on the session document (`IBookingRepository.SaveStatusAsync` does it), so a parallel change conflicts and is tried again.

## Overlapping sessions

"Is there an overlap" is a read, so two parallel requests could both pass. Inside the transaction, first `$inc` the field `scheduleVersion` on the doctor. The two transactions then conflict, and one is tried again and sees the other. See `docs/DATA_MODEL.md` section 4.

## Review hide limit

In one transaction:
1. Change the review to hidden **where** `visible` is true. No match: it is already hidden, so return without using a hide.
2. Update the doctor **where** `hideActionsUsed < limit`, with `$inc` 1 on `hideActionsUsed` and on `hiddenReviewCount`. No match: abort with `HIDE_LIMIT_REACHED`.

Showing again lowers `hiddenReviewCount` only. The rating never changes.

## Dates

`serviceDate` and "today" use `Asia/Kolkata`. India is UTC+5:30, so 7:00 pm UTC on Monday is already Tuesday in India. Test at 18:29 and 18:31 UTC.

## Tests that must exist

- 50 parallel holds on one slot: exactly 1 success. 20 rounds.
- Hold expires with the sweeper off: the next person gets it.
- 20 parallel confirms on different slots of one session: serials 1 to 20.
- The same idempotency key, in parallel and one after the other: one booking, same answer.
- An exception forced after each step of confirm: nothing is saved.

Use `Task.WhenAll` with a shared start signal, real MongoDB as a replica set, and separate service scopes. A test that sends requests one after another proves nothing.
