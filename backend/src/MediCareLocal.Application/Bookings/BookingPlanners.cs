using System.Globalization;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Bookings;

/// <summary>Tells the patient and the clinic about a new booking.</summary>
public sealed class BookingConfirmedPlanner(BookingMessages messages, IAppInfo app) : INotificationPlanner
{
    public string EventType => BookingEvents.ConfirmedEvent;

    public Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken) =>
        messages.PlanAsync(ids[BookingEvents.BookingId], BookingStatus.Confirmed, ToPatient, ToClinic, cancellationToken);

    private BookingText ToPatient(BookingView view, string name)
    {
        var (date, time, link) = (BookingMessages.DateOf(view), BookingMessages.TimeOf(view), $"{app.PublicUrl}/bookings");
        var (number, address) = (view.Booking.SerialNumber, view.ClinicAddress);
        return new(
            "booking_confirmed",
            $"Your visit on {date} is confirmed, serial number {number}",
            $"""
            Hello {name},

            Your booking is confirmed.

            Doctor: {view.DoctorName}
            Clinic: {view.ClinicName}, {address.Line1}, {address.City}
            Date and time: {date}, {time}
            Serial number: {number}

            Please arrive 10 minutes early. If your plans change, cancel here so that someone else can use the time: {link}

            In an emergency, call 112.
            """,
            $"Booking confirmed with {view.DoctorName} at {view.ClinicName}, {date} {time}. Serial number {number}. View or cancel: {link}");
    }

    private BookingText ToClinic(BookingView view)
    {
        var (date, time, link) = (BookingMessages.DateOf(view), BookingMessages.TimeOf(view), $"{app.PublicUrl}/clinic");
        var number = view.Booking.SerialNumber;
        return new(
            "booking_confirmed_clinic",
            $"New booking on {date}, serial number {number}",
            $"""
            Hello,

            {view.DoctorName} has a new booking on {date} at {time}, serial number {number}.
            See the bookings here:
            {link}
            """,
            $"New booking for {view.DoctorName}, {date} {time}. Serial number {number}. See it here: {link}");
    }
}

/// <summary>Tells the patient and the clinic that a booking is cancelled.</summary>
public sealed class BookingCancelledPlanner(BookingMessages messages, IAppInfo app) : INotificationPlanner
{
    public string EventType => BookingEvents.CancelledEvent;

    public Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken) =>
        messages.PlanAsync(ids[BookingEvents.BookingId], BookingStatus.Cancelled, ToPatient, ToClinic, cancellationToken);

    private BookingText ToPatient(BookingView view, string name)
    {
        var (date, time) = (BookingMessages.DateOf(view), BookingMessages.TimeOf(view));
        return new(
            "booking_cancelled",
            $"Your visit on {date} is cancelled",
            $"""
            Hello {name},

            your booking with {view.DoctorName} at {view.ClinicName} on {date}, {time} is cancelled.
            Book again: {app.PublicUrl}
            """,
            $"Your booking with {view.DoctorName} on {date} {time} is cancelled. Book again: {app.PublicUrl}");
    }

    private BookingText ToClinic(BookingView view)
    {
        var (date, time, link) = (BookingMessages.DateOf(view), BookingMessages.TimeOf(view), $"{app.PublicUrl}/clinic");
        var number = view.Booking.SerialNumber;
        return new(
            "booking_cancelled_clinic",
            $"Cancelled booking on {date}, serial number {number}",
            $"""
            Hello,

            the booking of {view.DoctorName} on {date} at {time}, serial number {number}, is cancelled.
            See the bookings here:
            {link}
            """,
            $"Cancelled booking for {view.DoctorName}, {date} {time}. Serial number {number}. See the bookings: {link}");
    }
}

/// <param name="Template">Key of the template.</param>
/// <param name="Subject">Of the email.</param>
/// <param name="Email">The whole text.</param>
/// <param name="Phone">The short text, for WhatsApp and SMS.</param>
public sealed record BookingText(string Template, string Subject, string Email, string Phone);

/// <summary>
/// Who is told about a booking, and how. No message names the specialty, and a message to the clinic does not name
/// the patient. The clinic sees the name after the login.
/// </summary>
public sealed class BookingMessages(
    IBookingRepository bookings, IPatientRepository patients, IClinicRepository clinics, PhoneChannel phone)
{
    // The texts move to the templates of NOTIF-03, with the other languages.
    private const int TemplateVersion = 1;
    private const string Locale = "en";

    /// <param name="bookingId">From the event.</param>
    /// <param name="expected">The status that the event is about. With another one, the message is out of date.</param>
    /// <param name="toPatient">Writes to the patient with this name.</param>
    /// <param name="toClinic">Writes to the clinic.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        string bookingId,
        BookingStatus expected,
        Func<BookingView, string, BookingText> toPatient,
        Func<BookingView, BookingText> toClinic,
        CancellationToken cancellationToken)
    {
        if (await bookings.ReadAsync(bookingId, cancellationToken) is not { } view)
        {
            return [];
        }

        var changed = view.Booking.Status == expected ? null : "BOOKING_CHANGED";
        var patient = await patients.ReadAsync(view.Booking.PatientId, cancellationToken);
        var clinic = await clinics.ReadAsync(view.Booking.Slot.ClinicId, cancellationToken);
        return
        [
            .. Plan(
                new Recipient(RecipientType.Patient, view.Booking.PatientId),
                await phone.ForPatientAsync(view.Booking.PatientId, cancellationToken),
                patient?.Phone,
                patient?.Email,
                patient is { Status: PatientStatus.Active } ? changed : "PERSON_ERASED",
                () => toPatient(view, patient!.Name)),

            // A clinic cannot give the consent whatsapp_messages, so its phone always gets an SMS. A suspended one still
            // has its bookings, but one that has closed withdrew its consent.
            .. Plan(
                new Recipient(RecipientType.Clinic, view.Booking.Slot.ClinicId),
                NotificationChannel.Sms,
                clinic?.Profile.Phone,
                clinic?.Email,
                clinic is null or { Status: ClinicStatus.Closed } ? "CLINIC_CHANGED" : changed,
                () => toClinic(view)),
        ];
    }

    /// <summary>In India, such as 31 Jan 2027.</summary>
    internal static string DateOf(BookingView view) =>
        view.Booking.Slot.ServiceDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>In India, such as 7:30 PM.</summary>
    internal static string TimeOf(BookingView view) =>
        IndiaTime.TimeOf(view.Booking.Slot.StartAt).ToString("h:mm tt", CultureInfo.InvariantCulture);

    private static IEnumerable<PlannedNotification> Plan(
        Recipient recipient, NotificationChannel phoneChannel, string? phone, string? email, string? skipReason, Func<BookingText> write)
    {
        if (skipReason is not null)
        {
            return
            [
                PlannedNotification.Skip(recipient, phoneChannel, skipReason),
                PlannedNotification.Skip(recipient, NotificationChannel.Email, skipReason),
            ];
        }

        var text = write();
        return
        [
            PlannedNotification.Send(
                recipient,
                phoneChannel,
                new OutgoingMessage { To = phone!, Template = text.Template, Locale = Locale, Text = text.Phone },
                TemplateVersion),
            PlannedNotification.Send(
                recipient,
                NotificationChannel.Email,
                new OutgoingMessage { To = email!, Template = text.Template, Locale = Locale, Subject = text.Subject, Text = text.Email },
                TemplateVersion),
        ];
    }
}
