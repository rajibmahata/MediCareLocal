using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Reviews;

/// <summary>Sends the patient the review link, on WhatsApp with the consent for it, and otherwise by email.</summary>
public sealed class ReviewRequestPlanner(
    IBookingRepository bookings, IPatientRepository patients, IReviewRepository reviews, PhoneChannel phone, IAppInfo app, TimeProvider time)
    : INotificationPlanner
{
    // The texts move to the templates of NOTIF-03, with the other languages.
    private const int TemplateVersion = 1;

    public string EventType => BookingEvents.ReviewRequestEvent;

    public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken)
    {
        if (await bookings.ReadAsync(ids[BookingEvents.BookingId], cancellationToken) is not { } view)
        {
            return [];
        }

        var recipient = new Recipient(RecipientType.Patient, view.Booking.PatientId);
        var isWhatsapp = await phone.ForPatientAsync(recipient.Id, cancellationToken) == NotificationChannel.Whatsapp;
        if (await patients.ReadAsync(recipient.Id, cancellationToken) is not { Status: PatientStatus.Active } patient)
        {
            return [Skip("PERSON_ERASED")];
        }

        if (!view.Booking.IsInReviewTime(time.GetUtcNow().UtcDateTime))
        {
            return [Skip("BOOKING_CHANGED")];
        }

        if (await reviews.ReadIsReviewedAsync(view.Booking.Id, cancellationToken))
        {
            return [Skip("ALREADY_REVIEWED")];
        }

        var text = $"How was your visit to {view.ClinicName}? Leave a rating: {app.PublicUrl}/bookings?review={view.Booking.Id}. "
            + "Please do not include medical details.";
        var email = Plan(NotificationChannel.Email, patient.Email, $"How was your visit to {view.ClinicName}?");

        // Never by SMS, also when WhatsApp fails (docs/NOTIFICATIONS.md, section 2).
        return [isWhatsapp ? Plan(NotificationChannel.Whatsapp, patient.Phone, subject: null, email) : email];

        PlannedNotification Skip(string reason)
        {
            var email = PlannedNotification.Skip(recipient, NotificationChannel.Email, reason);
            return isWhatsapp ? PlannedNotification.Skip(recipient, NotificationChannel.Whatsapp, reason, email) : email;
        }

        PlannedNotification Plan(NotificationChannel channel, string to, string? subject, PlannedNotification? fallback = null) =>
            PlannedNotification.Send(
                recipient,
                channel,
                new OutgoingMessage { To = to, Template = "review_request", Locale = "en", Subject = subject, Text = text },
                TemplateVersion,
                fallback);
    }
}

/// <summary>
/// Tells the doctor and the clinic about a new review, by email. The text is not in the message, because a patient may
/// have written medical details in it.
/// </summary>
public sealed class ReviewPostedPlanner(
    IBookingRepository bookings, IClinicRepository clinics, IStaffUserRepository staff, IAppInfo app) : INotificationPlanner
{
    private const int TemplateVersion = 1;

    public string EventType => ReviewEvents.PostedEvent;

    public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken)
    {
        if (await bookings.ReadAsync(ids[BookingEvents.BookingId], cancellationToken) is not { } view)
        {
            return [];
        }

        var (doctorId, clinicId) = (view.Booking.Slot.DoctorId, view.Booking.Slot.ClinicId);
        var clinic = await clinics.ReadAsync(clinicId, cancellationToken);
        var login = await staff.ReadAcceptedDoctorAsync(doctorId, cancellationToken);
        return
        [
            clinic is null or { Status: ClinicStatus.Closed }
                ? PlannedNotification.Skip(new Recipient(RecipientType.Clinic, clinicId), NotificationChannel.Email, "CLINIC_CHANGED")
                : Plan(new Recipient(RecipientType.Clinic, clinicId), clinic.Email, $"{app.PublicUrl}/clinic"),
            login is null
                ? PlannedNotification.Skip(new Recipient(RecipientType.Doctor, doctorId), NotificationChannel.Email, "EMAIL_NOT_CONFIRMED")
                : Plan(new Recipient(RecipientType.Doctor, login.Id), login.Email, app.PublicUrl),
        ];

        PlannedNotification Plan(Recipient recipient, string to, string link) => PlannedNotification.Send(
            recipient,
            NotificationChannel.Email,
            new OutgoingMessage
            {
                To = to,
                Template = "review_posted",
                Locale = "en",
                Subject = $"New review for {view.DoctorName}",
                Text = $"""
                    Hello,

                    a patient has left a review for {view.DoctorName}. Read it here:
                    {link}
                    """,
            },
            TemplateVersion);
    }
}
