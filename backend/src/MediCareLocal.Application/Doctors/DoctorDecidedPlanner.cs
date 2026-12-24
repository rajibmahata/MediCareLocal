using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>Tells a doctor, and the clinics where the doctor works, what an admin decided. By email only.</summary>
public sealed class DoctorDecidedPlanner(
    IDoctorRepository doctors, IAffiliationRepository affiliations, IStaffUserRepository staff, IAppInfo app) : INotificationPlanner
{
    // The texts move to the templates of NOTIF-03, with the other languages.
    private const int TemplateVersion = 1;

    public string EventType => DecideDoctorHandler.DecidedEvent;

    public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken)
    {
        if (await doctors.ReadAsync(ids[DecideDoctorHandler.DoctorId], cancellationToken) is not { } doctor)
        {
            return [];
        }

        var clinics = await affiliations.ReadClinicsOfAsync(doctor.Id, cancellationToken);
        var login = await staff.ReadAcceptedDoctorAsync(doctor.Id, cancellationToken);

        // A newer decision has its own message. After a rejection the doctor may be PENDING again, or has closed.
        var decision = doctor.LastDecision;
        var isOver = decision is null || decision.Id != ids[DecideDoctorHandler.DecisionId] || doctor.Status != StatusAfter(decision.Action);
        List<PlannedNotification> planned = [];
        foreach (var clinic in clinics)
        {
            planned.Add(Plan(new Recipient(RecipientType.Clinic, clinic.Id), clinic.Email, $"{app.PublicUrl}/clinic"));
        }

        // Before the invitation is opened, nobody has proved that the email belongs to the doctor.
        planned.Add(login is null
            ? PlannedNotification.Skip(new Recipient(RecipientType.Doctor, doctor.Id), NotificationChannel.Email, "EMAIL_NOT_CONFIRMED")
            : Plan(new Recipient(RecipientType.Doctor, login.Id), login.Email, app.PublicUrl));
        return planned;

        PlannedNotification Plan(Recipient recipient, string to, string link)
        {
            if (isOver)
            {
                return PlannedNotification.Skip(recipient, NotificationChannel.Email, "DOCTOR_CHANGED");
            }

            var (template, subject, text) = Write(decision!.Action, doctor.Identity.Name, doctor.StatusReason, link);
            return PlannedNotification.Send(
                recipient,
                NotificationChannel.Email,
                new OutgoingMessage { To = to, Template = template, Locale = nameof(Locale.En).ToLowerInvariant(), Subject = subject, Text = text },
                TemplateVersion);
        }
    }

    private static VerificationStatus StatusAfter(DoctorAction action) => action switch
    {
        DoctorAction.Reject => VerificationStatus.Rejected,
        DoctorAction.Suspend => VerificationStatus.Suspended,
        _ => VerificationStatus.Verified,
    };

    private static (string Template, string Subject, string Text) Write(DoctorAction action, string name, string? reason, string link) => action switch
    {
        DoctorAction.Approve => (
            "doctor_verified",
            $"{name} is verified",
            $"""
            Hello,

            we have checked the registration of {name}, and patients can now find the profile.
            {link}
            """),
        DoctorAction.Reject => (
            "doctor_rejected",
            $"The registration of {name} needs a correction",
            $"""
            Hello,

            we could not verify {name} yet. Reason: {reason}
            The doctor can correct the name and the registration, and the clinic can upload a new certificate:
            {link}
            """),
        DoctorAction.Suspend => (
            "doctor_suspended",
            $"{name} is suspended",
            $"""
            Hello,

            patients cannot find {name} at the moment. Reason: {reason}
            See the details here:
            {link}
            """),
        DoctorAction.Restore => (
            "doctor_restored",
            $"{name} is live again",
            $"""
            Hello,

            {name} is no longer suspended, and patients can find the profile again.
            {link}
            """),
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown decision."),
    };
}
