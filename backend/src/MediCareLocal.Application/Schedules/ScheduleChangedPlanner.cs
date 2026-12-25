using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Schedules;

/// <summary>
/// Tells people that sessions with bookings were cancelled. The event names either one booking, and its patient gets a
/// link to pick a new time, or the whole change, and the doctor, the clinic and the admins get one summary.
/// </summary>
public sealed class ScheduleChangedPlanner(
    BookingMessages messages,
    BookingLink bookingLink,
    IScheduleRepository schedules,
    IDoctorRepository doctors,
    IClinicRepository clinics,
    IStaffUserRepository staff,
    IAppInfo app) : INotificationPlanner
{
    public string EventType => BookingEvents.ScheduleChangedEvent;

    public Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken) =>
        ids.TryGetValue(BookingEvents.BookingId, out var bookingId)
            ? messages.PlanAsync(bookingId, BookingStatus.NeedsReschedule, ToPatient, toClinic: null, cancellationToken)
            : PlanSummaryAsync(ids[BookingEvents.ChangeId], cancellationToken);

    private async Task<IReadOnlyList<PlannedNotification>> PlanSummaryAsync(string changeId, CancellationToken cancellationToken)
    {
        if (await schedules.ReadChangeAsync(changeId, cancellationToken) is not { } change)
        {
            return [];
        }

        var link = change.Sessions[0].Link;
        if (await doctors.ReadAsync(link.DoctorId, cancellationToken) is not { } doctor
            || await clinics.ReadAsync(link.ClinicId, cancellationToken) is not { } clinic)
        {
            return [];
        }

        var what = Describe(change, doctor.Identity.Name, clinic.Profile.Name);
        List<PlannedNotification> planned =
        [
            // Neither a clinic nor a doctor can give the consent whatsapp_messages, so their phones always get an SMS.
            .. BookingMessages.Plan(
                new Recipient(RecipientType.Clinic, clinic.Id),
                NotificationChannel.Sms,
                clinic.Profile.Phone,
                clinic.Email,
                clinic.Status == ClinicStatus.Closed ? "CLINIC_CHANGED" : null,
                () => Summary(what, $"{app.PublicUrl}/clinic")),
        ];

        // Before the invitation is opened, nobody has proved that the email belongs to the doctor.
        var login = await staff.ReadAcceptedDoctorAsync(doctor.Id, cancellationToken);
        planned.AddRange(BookingMessages.Plan(
            new Recipient(RecipientType.Doctor, login?.Id ?? doctor.Id),
            NotificationChannel.Sms,
            doctor.Profile.ContactNumber,
            login?.Email,
            login is null ? "EMAIL_NOT_CONFIRMED" : doctor.Status == VerificationStatus.Closed ? "ACCOUNT_CLOSED" : null,
            () => Summary(what, app.PublicUrl)));

        // The login of an admin has no phone number.
        foreach (var admin in await staff.ReadApproversAsync(cancellationToken))
        {
            planned.AddRange(BookingMessages.Plan(
                new Recipient(RecipientType.Admin, admin.Id),
                NotificationChannel.Sms,
                phone: null,
                admin.Email,
                skipReason: null,
                () => Summary(what, $"{app.PublicUrl}/admin")));
        }

        return planned;
    }

    private BookingText ToPatient(BookingView view, string name)
    {
        var (date, time, link) = (BookingMessages.DateOf(view), BookingMessages.TimeOf(view), bookingLink.AddressOf(view.Booking.Id));
        return new(
            "schedule_changed",
            $"Your visit on {date} needs a new time",
            $"""
            Hello {name},

            {view.DoctorName} has changed the session on {date} at {view.ClinicName}, so your booking at {time} cannot take place.
            Choose a new time or cancel here: {link}

            In an emergency, call 112.
            """,
            $"{view.DoctorName} has changed the session on {date} at {view.ClinicName}. Your {time} booking needs a new time. Choose one or cancel: {link}");
    }

    private static BookingText Summary(string what, string link) => new(
        "schedule_changed_summary",
        "A session with bookings is cancelled",
        $"""
        Hello,

        {what}
        The patients are asked to choose a new time or to cancel. See the details here:
        {link}
        """,
        $"{what} See: {link}");

    private static string Describe(CancelledSessions change, string doctor, string clinic)
    {
        var (first, last) = (change.Sessions[0], change.Sessions[^1]);
        var sessions = change.Sessions.Count == 1
            ? $"The session of {doctor} at {clinic} on {BookingMessages.DateOf(first.ServiceDate)}, {BookingMessages.TimeOf(first.StartAt)} is cancelled."
            : first.ServiceDate == last.ServiceDate
                ? $"{change.Sessions.Count} sessions of {doctor} at {clinic} on {BookingMessages.DateOf(first.ServiceDate)} are cancelled."
                : $"{change.Sessions.Count} sessions of {doctor} at {clinic} from {BookingMessages.DateOf(first.ServiceDate)} to {BookingMessages.DateOf(last.ServiceDate)} are cancelled.";
        return change.AffectedBookings == 1 ? $"{sessions} 1 booking needs a new time." : $"{sessions} {change.AffectedBookings} bookings need a new time.";
    }
}
