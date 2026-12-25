namespace MediCareLocal.Domain.Schedules;

/// <summary>How patients get a place. Only <see cref="Slot"/> is accepted until decision D-01 is made.</summary>
public enum SessionMode
{
    Slot,
    Token,
}

public enum SessionStatus
{
    Open,
    Cancelled,
}

public enum CancelReason
{
    DayOff,

    /// <summary>The weekly pattern no longer has this session.</summary>
    PatternChanged,

    /// <summary>The doctor left the clinic.</summary>
    LinkEnded,

    /// <summary>Somebody cancelled this one session. The weekly pattern does not bring it back.</summary>
    ByHand,
}

/// <summary>A block of time when a doctor sits at a clinic on one date.</summary>
/// <param name="Id">Of the session.</param>
/// <param name="Link">The doctor and the clinic.</param>
/// <param name="ServiceDate">The date in India.</param>
/// <param name="StartAt">In UTC.</param>
/// <param name="EndAt">In UTC.</param>
/// <param name="SlotMinutes">The length of one visit.</param>
/// <param name="FromPattern">False for a session that was added for one date only.</param>
/// <param name="Status">Open, or cancelled.</param>
/// <param name="CancelReason">Only of a cancelled session.</param>
public sealed record VisitSession(
    string Id,
    ScheduleLink Link,
    DateOnly ServiceDate,
    DateTime StartAt,
    DateTime EndAt,
    int SlotMinutes,
    bool FromPattern,
    SessionStatus Status = SessionStatus.Open,
    CancelReason? CancelReason = null)
{
    public SessionMode Mode { get; init; } = SessionMode.Slot;

    public bool IsOpen => Status == SessionStatus.Open;

    public bool Overlaps(VisitSession other) => StartAt < other.EndAt && EndAt > other.StartAt;

    /// <summary>The visits, one after the other. Time at the end that is too short for a visit is left out.</summary>
    public IEnumerable<(DateTime StartAt, DateTime EndAt)> SlotTimes()
    {
        var length = TimeSpan.FromMinutes(SlotMinutes);
        for (var start = StartAt; start + length <= EndAt; start += length)
        {
            yield return (start, start + length);
        }
    }
}

/// <summary>The link between a doctor and a clinic, as far as a schedule needs it.</summary>
public sealed record ScheduleLink(string AffiliationId, string ClinicId, string DoctorId);
