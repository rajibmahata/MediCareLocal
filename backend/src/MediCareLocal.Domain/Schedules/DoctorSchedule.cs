namespace MediCareLocal.Domain.Schedules;

/// <summary>The weekly pattern of a doctor at one clinic, with the days off there.</summary>
public sealed record WeeklyPattern(ScheduleLink Link, IReadOnlyList<WeeklyTemplate> Templates, IReadOnlySet<DateOnly> DaysOff);

/// <summary>
/// Everything that a doctor has planned, at all clinics. It works out which sessions a weekly pattern still
/// needs, and whether two of them are at the same time (BR-4).
/// </summary>
/// <param name="patterns">One for each clinic.</param>
/// <param name="sessions">The sessions of today and later, also the cancelled ones.</param>
/// <param name="now">In UTC. What has started already does not change.</param>
public sealed class DoctorSchedule(IReadOnlyList<WeeklyPattern> patterns, IReadOnlyList<VisitSession> sessions, DateTime now)
{
    /// <summary>How far ahead patients can book.</summary>
    public const int DaysAhead = 30;

    public IReadOnlyList<WeeklyPattern> Patterns { get; } = patterns;

    /// <summary>The dates on which the sessions of a pattern must exist: today and the 30 days after it.</summary>
    public IEnumerable<DateOnly> DatesAhead => Enumerable.Range(0, DaysAhead + 1).Select(IndiaTime.DateOf(now).AddDays);

    /// <summary>The open sessions that have not started yet.</summary>
    public IEnumerable<VisitSession> Upcoming => sessions.Where(session => session.IsOpen && session.StartAt > now);

    /// <summary>The open sessions at one clinic that are not over, also the one that is going on now.</summary>
    public IEnumerable<VisitSession> Remaining(ScheduleLink link) =>
        sessions.Where(session => session.Link == link && session.IsOpen && session.EndAt > now);

    public WeeklyPattern PatternOf(ScheduleLink link) =>
        Patterns.FirstOrDefault(pattern => pattern.Link == link) ?? new WeeklyPattern(link, [], new HashSet<DateOnly>());

    /// <summary>The same doctor with another pattern at one clinic.</summary>
    public DoctorSchedule With(WeeklyPattern pattern) =>
        new([.. Patterns.Where(other => other.Link != pattern.Link), pattern], sessions, now);

    /// <summary>The same doctor after these sessions were cancelled.</summary>
    public DoctorSchedule Without(IReadOnlyCollection<VisitSession> cancelled, CancelReason reason)
    {
        var ids = cancelled.Select(session => session.Id).ToHashSet();
        return new DoctorSchedule(
            Patterns,
            [.. sessions.Select(session => ids.Contains(session.Id)
                ? session with { Status = SessionStatus.Cancelled, CancelReason = reason }
                : session)],
            now);
    }

    /// <summary>
    /// The upcoming sessions that came from the pattern of this clinic and that it does not have any more.
    /// A session that was added for one date is never one of them.
    /// </summary>
    public IReadOnlyList<VisitSession> Outdated(ScheduleLink link)
    {
        var pattern = PatternOf(link);
        return [.. Upcoming.Where(session => session.Link == link && session.FromPattern
            && !pattern.Templates.Any(template => template.IsOn(session.ServiceDate) && IsFrom(session, template)))];
    }

    /// <summary>The sessions that the pattern of this clinic has on these dates, and that do not exist yet.</summary>
    public IReadOnlyList<VisitSession> Missing(ScheduleLink link, IEnumerable<DateOnly> dates)
    {
        var pattern = PatternOf(link);
        var there = sessions
            .Where(session => session.Link == link && session.FromPattern && (session.IsOpen || session.CancelReason == CancelReason.ByHand))
            .Select(session => session.StartAt)
            .ToHashSet();
        return [.. dates.Distinct()
            .Where(date => !pattern.DaysOff.Contains(date))
            .SelectMany(date => pattern.Templates.Where(template => template.IsOn(date)).Select(template => Create(link, date, template)))
            .Where(session => session.StartAt > now && !there.Contains(session.StartAt))];
    }

    /// <summary>
    /// True when the doctor is somewhere else at that time, at any clinic. That is an open session, or one that a
    /// pattern will have on a date for which no sessions exist yet.
    /// </summary>
    public bool IsBusyDuring(VisitSession session) =>
        sessions.Any(other => other.IsOpen && other.Overlaps(session))
        || Patterns.Any(pattern => Missing(pattern.Link, [session.ServiceDate]).Any(session.Overlaps));

    /// <summary>True when this new pattern cannot be combined with itself, another pattern or a session.</summary>
    public bool Conflicts(WeeklyPattern pattern)
    {
        var others = Patterns.Where(other => other.Link != pattern.Link).SelectMany(other => other.Templates).ToList();
        for (var i = 0; i < pattern.Templates.Count; i++)
        {
            if (others.Concat(pattern.Templates.Skip(i + 1)).Any(pattern.Templates[i].Overlaps))
            {
                return true;
            }
        }

        // A session that is going on now ends today, so it is no reason to refuse a pattern.
        var upcoming = Upcoming.ToList();
        return With(pattern).Missing(pattern.Link, upcoming.Select(session => session.ServiceDate))
            .Any(missing => upcoming.Exists(missing.Overlaps));
    }

    /// <summary>
    /// The sessions to create now. One that overlaps an open session is left out, so the worker never stops
    /// at it, and the unique indexes are only a second check.
    /// </summary>
    public IReadOnlyList<VisitSession> ToCreate(ScheduleLink link)
    {
        var open = sessions.Where(session => session.IsOpen).ToList();
        return [.. Missing(link, DatesAhead).Where(missing => !open.Exists(missing.Overlaps))];
    }

    private static bool IsFrom(VisitSession session, WeeklyTemplate template) =>
        session.SlotMinutes == template.SlotMinutes
        && session.StartAt == IndiaTime.ToUtc(session.ServiceDate, template.StartTime)
        && session.EndAt == IndiaTime.ToUtc(session.ServiceDate, template.EndTime);

    private static VisitSession Create(ScheduleLink link, DateOnly date, WeeklyTemplate template) => new(
        EntityId.New(),
        link,
        date,
        IndiaTime.ToUtc(date, template.StartTime),
        IndiaTime.ToUtc(date, template.EndTime),
        template.SlotMinutes,
        FromPattern: true);
}
