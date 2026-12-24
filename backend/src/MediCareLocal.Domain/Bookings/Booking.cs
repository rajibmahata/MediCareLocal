namespace MediCareLocal.Domain.Bookings;

/// <summary>The arrows between them are in <c>docs/WORKFLOWS.md</c>, section 5.</summary>
public enum BookingStatus
{
    Confirmed,

    /// <summary>The patient has arrived.</summary>
    Waiting,

    InProgress,
    Done,
    NoShow,
    Cancelled,

    /// <summary>The doctor changed the session, and the patient has not picked a new time yet.</summary>
    NeedsReschedule,

    /// <summary>Closed, because a new booking took its place.</summary>
    Rescheduled,
}

/// <summary>All that is stored about who the visit is for. Never a name, an age or a reason.</summary>
public enum BookingFor
{
    Self,
    Family,
}

public sealed record StatusChange(BookingStatus Status, DateTime At);

/// <summary>What was booked: one slot of a doctor at a clinic.</summary>
/// <param name="SlotId">The slot.</param>
/// <param name="SessionId">The session that the slot is part of.</param>
/// <param name="ClinicId">Where the visit is.</param>
/// <param name="DoctorId">Who the visit is with.</param>
/// <param name="ServiceDate">The date in India.</param>
/// <param name="StartAt">In UTC.</param>
public sealed record BookedSlot(
    string SlotId, string SessionId, string ClinicId, string DoctorId, DateOnly ServiceDate, DateTime StartAt);

/// <summary>A visit of a patient. There is no medical field here, and there must never be one.</summary>
public sealed class Booking(
    string id,
    string patientId,
    BookedSlot slot,
    int serialNumber,
    BookingFor bookingFor,
    string idempotencyKey,
    IReadOnlyList<StatusChange> history,
    string? rescheduledFrom = null)
{
    public string Id { get; } = id;

    public string PatientId { get; } = patientId;

    public BookedSlot Slot { get; } = slot;

    /// <summary>In the order of booking, for one doctor, clinic and date. A cancelled booking keeps it, and nobody gets it again.</summary>
    public int SerialNumber { get; } = serialNumber;

    public BookingFor BookingFor { get; } = bookingFor;

    /// <summary>Chosen by the app of the patient, so that a repeated request does not book twice.</summary>
    public string IdempotencyKey { get; } = idempotencyKey;

    /// <summary>The booking whose place this one took. Empty when there is none.</summary>
    public string? RescheduledFrom { get; } = rescheduledFrom;

    /// <summary>Every status with its time. The last one counts.</summary>
    public IReadOnlyList<StatusChange> History { get; private set; } = history;

    public BookingStatus Status => History[^1].Status;

    /// <summary>The slot belongs to this booking, so nobody else can book it.</summary>
    public bool KeepsSlot => Status is BookingStatus.Confirmed or BookingStatus.Waiting or BookingStatus.InProgress or BookingStatus.Done;

    public static Booking Confirm(
        string id,
        string patientId,
        BookedSlot slot,
        int serialNumber,
        BookingFor bookingFor,
        string idempotencyKey,
        DateTime now,
        string? rescheduledFrom = null) =>
        new(id, patientId, slot, serialNumber, bookingFor, idempotencyKey, [new StatusChange(BookingStatus.Confirmed, now)], rescheduledFrom);

    /// <returns>False when the status does not allow it. Then nothing has changed.</returns>
    public bool Cancel(DateTime now)
    {
        if (Status is not (BookingStatus.Confirmed or BookingStatus.Waiting or BookingStatus.NeedsReschedule))
        {
            return false;
        }

        History = [.. History, new StatusChange(BookingStatus.Cancelled, now)];
        return true;
    }

    /// <summary>Closes the booking, because a new one takes its place.</summary>
    /// <returns>False when the status does not allow it. Then nothing has changed.</returns>
    public bool Reschedule(DateTime now)
    {
        if (Status is not (BookingStatus.Confirmed or BookingStatus.NeedsReschedule))
        {
            return false;
        }

        History = [.. History, new StatusChange(BookingStatus.Rescheduled, now)];
        return true;
    }
}
