using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Schedules;

/// <summary>
/// The weekly patterns, days off, sessions and slots. Methods with Read need no transaction, and are only to
/// show something. The others take part in the unit of work.
/// </summary>
public interface IScheduleRepository
{
    /// <summary>A link of the clinic or the doctor who calls.</summary>
    Task<LinkState?> FindLinkAsync(string affiliationId, CancellationToken cancellationToken);

    /// <summary>A session of the clinic or the doctor who calls, also a cancelled one.</summary>
    Task<VisitSession?> FindSessionAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>For the worker: all links of a doctor.</summary>
    Task<IReadOnlyList<LinkState>> FindLinksAsync(string doctorId, CancellationToken cancellationToken);

    /// <summary>
    /// What a doctor has planned from today on, at every clinic. A clinic may only learn from it that a time
    /// is taken, and never where the doctor is.
    /// </summary>
    Task<DoctorSchedule> FindScheduleAsync(string doctorId, CancellationToken cancellationToken);

    /// <summary>
    /// Raises <c>scheduleVersion</c> of the doctor. Two transactions that both do this collide, and one of them
    /// runs again and sees the other. So call it before every change of a schedule.
    /// </summary>
    Task LockAsync(string doctorId, CancellationToken cancellationToken);

    Task ReplaceTemplatesAsync(ScheduleLink link, IReadOnlyList<WeeklyTemplate> templates, CancellationToken cancellationToken);

    Task AddDayOffAsync(ScheduleLink link, DateOnly date, CancellationToken cancellationToken);

    /// <param name="link">The doctor and the clinic.</param>
    /// <param name="date">Nothing means every day off.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task RemoveDaysOffAsync(ScheduleLink link, DateOnly? date, CancellationToken cancellationToken);

    /// <summary>Saves the sessions, each with its slots.</summary>
    Task AddSessionsAsync(IReadOnlyList<VisitSession> sessions, CancellationToken cancellationToken);

    /// <summary>The ids of those sessions that have a booked slot.</summary>
    Task<IReadOnlySet<string>> FindBookedAsync(IReadOnlyCollection<string> sessionIds, CancellationToken cancellationToken);

    /// <summary>Cancels the sessions and blocks all their slots.</summary>
    /// <param name="sessionIds">Open sessions.</param>
    /// <param name="reason">Why they end.</param>
    /// <param name="changeId">Finds the sessions again for the message about the change.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task CancelAsync(IReadOnlyCollection<string> sessionIds, CancelReason reason, string changeId, CancellationToken cancellationToken);

    /// <summary>The pattern of a link of the clinic or the doctor who calls, with the days off from today on.</summary>
    Task<WeeklyPattern?> ReadPatternAsync(string affiliationId, CancellationToken cancellationToken);

    /// <summary>The sessions of the clinic or the doctor who calls, by time. The dates are in India, and both count.</summary>
    Task<IReadOnlyList<PlannedSession>> ReadSessionsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>For the worker: what was cancelled together, to tell people about it.</summary>
    Task<CancelledSessions?> ReadChangeAsync(string changeId, CancellationToken cancellationToken);

    /// <summary>For the worker: every doctor who has a weekly pattern.</summary>
    Task<IReadOnlyList<string>> ReadDoctorsWithPatternAsync(CancellationToken cancellationToken);
}

public sealed record LinkState(
    ScheduleLink Link, AffiliationStatus Affiliation, ClinicStatus Clinic, VerificationStatus Doctor)
{
    /// <summary>
    /// A doctor can plan before an admin has checked them, so that there are free times on the first day. Nobody
    /// sees them before that.
    /// </summary>
    public bool CanPlan =>
        Affiliation == AffiliationStatus.Active
        && Clinic == ClinicStatus.Active
        && Doctor is (VerificationStatus.Pending or VerificationStatus.Verified);
}

public sealed record PlannedSession(VisitSession Session, int BookedCount);

/// <param name="Sessions">By time, all of one doctor at one clinic. Never empty.</param>
/// <param name="AffectedBookings">How many bookings needed a new time because of it, also when they have one by now.</param>
public sealed record CancelledSessions(IReadOnlyList<VisitSession> Sessions, int AffectedBookings);
