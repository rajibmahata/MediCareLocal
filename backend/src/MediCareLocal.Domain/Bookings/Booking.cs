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
    /// <summary>The visit is still to come, or is going on.</summary>
    public static readonly IReadOnlyList<BookingStatus> Open = [BookingStatus.Confirmed, BookingStatus.Waiting, BookingStatus.InProgress];

    /// <summary>What becomes of a booking that is still open when its day is over.</summary>
    public static readonly IReadOnlyDictionary<BookingStatus, BookingStatus> AtDayEnd = new Dictionary<BookingStatus, BookingStatus>
    {
        [BookingStatus.Confirmed] = BookingStatus.NoShow,
        [BookingStatus.Waiting] = BookingStatus.NoShow,
        [BookingStatus.InProgress] = BookingStatus.Done,
        [BookingStatus.NeedsReschedule] = BookingStatus.Cancelled,
    };

    /// <summary>The arrows that the front desk follows. The last one corrects a wrong no-show.</summary>
    private static readonly HashSet<(BookingStatus From, BookingStatus To)> QueueArrows =
    [
        (BookingStatus.Confirmed, BookingStatus.Waiting),
        (BookingStatus.Confirmed, BookingStatus.NoShow),
        (BookingStatus.Waiting, BookingStatus.InProgress),
        (BookingStatus.Waiting, BookingStatus.NoShow),
        (BookingStatus.InProgress, BookingStatus.Done),
        (BookingStatus.NoShow, BookingStatus.Done),
    ];

    private static readonly TimeSpan UndoTime = TimeSpan.FromSeconds(10);

    /// <summary>Longer than the time to undo, so that an undo that is still being saved cannot meet a review.</summary>
    private static readonly TimeSpan ReviewAfter = 2 * UndoTime;

    private static readonly TimeSpan ReviewTime = TimeSpan.FromDays(30);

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

    /// <summary>The status that the booking was loaded with. A change is saved only while the booking still has it.</summary>
    public BookingStatus LoadedStatus { get; } = history[^1].Status;

    /// <summary>The slot belongs to this booking, so nobody else can book it.</summary>
    public bool KeepsSlot => Status is BookingStatus.Confirmed or BookingStatus.Waiting or BookingStatus.InProgress or BookingStatus.Done;

    /// <summary>When the visit was marked as done. Empty when it is not.</summary>
    public DateTime? DoneAt => Status == BookingStatus.Done ? History[^1].At : null;

    /// <summary>
    /// The patient can cancel or move the booking until the visit starts. When the doctor changed the session there is
    /// no visit that starts, so the patient has time until the day end closes the booking.
    /// </summary>
    public bool IsTooLateForPatient(DateTime now) => Status != BookingStatus.NeedsReschedule && Slot.StartAt <= now;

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

    /// <summary>
    /// The patient can review a visit that is done, for 30 days. It starts when the front desk can no longer take the
    /// tap back, because a review stays. Whether there is a review already is not known here.
    /// </summary>
    public bool IsInReviewTime(DateTime now) => DoneAt is { } done && now > done + ReviewAfter && now <= done + ReviewTime;

    /// <returns>False when the status does not allow it. Then nothing has changed.</returns>
    public bool Cancel(DateTime now)
    {
        if (Status is not (BookingStatus.Confirmed or BookingStatus.Waiting or BookingStatus.NeedsReschedule))
        {
            return false;
        }

        Add(BookingStatus.Cancelled, now);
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

        Add(BookingStatus.Rescheduled, now);
        return true;
    }

    /// <summary>The doctor changed the session, so the patient must pick a new time or cancel.</summary>
    /// <returns>False when the status does not allow it. Then nothing has changed.</returns>
    public bool AskForNewTime(DateTime now)
    {
        if (Status != BookingStatus.Confirmed)
        {
            return false;
        }

        Add(BookingStatus.NeedsReschedule, now);
        return true;
    }

    /// <summary>
    /// The front desk moves the booking on the day of the visit. A no-show needs a visit that should have started,
    /// and can be corrected to done until the end of the next day.
    /// </summary>
    /// <returns>False when the status or the time does not allow it. Then nothing has changed.</returns>
    public bool MoveInQueue(BookingStatus next, DateTime now)
    {
        var today = IndiaTime.DateOf(now);
        var isInTime = Status == BookingStatus.NoShow ? today <= Slot.ServiceDate.AddDays(1) : today == Slot.ServiceDate;
        if (!QueueArrows.Contains((Status, next)) || !isInTime || (next == BookingStatus.NoShow && now < Slot.StartAt))
        {
            return false;
        }

        Add(next, now);
        return true;
    }

    /// <summary>
    /// Takes back a wrong tap of the front desk within 10 seconds, as if it had not happened. A booking never opens
    /// again after its day, so what the day end did cannot be taken back.
    /// </summary>
    /// <param name="change">The change to take back. It must be the latest one.</param>
    /// <param name="now">In UTC.</param>
    /// <returns>False when it is another change, or too late. Then nothing has changed.</returns>
    public bool UndoInQueue(BookingStatus change, DateTime now)
    {
        if (Status != change || History.Count < 2 || now - History[^1].At > UndoTime)
        {
            return false;
        }

        var before = History[^2].Status;
        var staysClosed = before == BookingStatus.NoShow;
        if (!QueueArrows.Contains((before, change)) || (!staysClosed && IndiaTime.DateOf(now) != Slot.ServiceDate))
        {
            return false;
        }

        History = [.. History.SkipLast(1)];
        return true;
    }

    /// <summary>Closes a booking that is still open after its date in India.</summary>
    /// <returns>False when its day is not over, or it is closed already. Then nothing has changed.</returns>
    public bool CloseAtDayEnd(DateTime now)
    {
        if (IndiaTime.DateOf(now) <= Slot.ServiceDate || !AtDayEnd.TryGetValue(Status, out var end))
        {
            return false;
        }

        Add(end, now);
        return true;
    }

    private void Add(BookingStatus status, DateTime now) => History = [.. History, new StatusChange(status, now)];
}
