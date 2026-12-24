using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

/// <summary>Tells the admins who approve that a clinic waits, and tells the clinic that we have its details.</summary>
public sealed class ClinicSubmittedPlanner(IClinicRepository clinics, IStaffUserRepository staff, IAppInfo app) : INotificationPlanner
{
    public string EventType => ClinicEvents.SubmittedEvent;

    public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken)
    {
        if (await clinics.ReadAsync(ids[ClinicEvents.ClinicId], cancellationToken) is not { } clinic)
        {
            return [];
        }

        var admins = await staff.ReadApproversAsync(cancellationToken);
        var toClinic = new Recipient(RecipientType.Clinic, clinic.Id);
        var toAdmins = admins.Select(admin => (To: new Recipient(RecipientType.Admin, admin.Id), admin.Email)).ToList();
        if (clinic.Status != ClinicStatus.Pending)
        {
            return [.. toAdmins.Select(admin => admin.To).Append(toClinic)
                .Select(recipient => PlannedNotification.Skip(recipient, NotificationChannel.Email, ClinicMessages.Changed))];
        }

        // Without the name: anyone can type one, such as a false address to log in, and the admins trust this email.
        var name = clinic.Profile.Name;
        List<PlannedNotification> planned = [.. toAdmins.Select(admin => PlannedNotification.Send(
            admin.To,
            NotificationChannel.Email,
            ClinicMessages.Email(
                admin.Email,
                "clinic_submitted_admin",
                "A clinic waits for approval",
                $"""
                Hello,

                a clinic in PIN code {clinic.Profile.PinCode} waits for a decision. Please check it within 48 hours:
                {app.PublicUrl}/admin
                """),
            ClinicMessages.TemplateVersion))];

        planned.Add(await staff.HasAcceptedInvitationAsync(clinic.Email, clinic.Id, cancellationToken)
            ? PlannedNotification.Send(
                toClinic,
                NotificationChannel.Email,
                ClinicMessages.Email(
                    clinic.Email,
                    "clinic_submitted",
                    $"We have the details of {name}",
                    $"""
                    Hello,

                    we check the details of {name} and tell you the result, usually within 48 hours.
                    You can see and change them here:
                    {app.PublicUrl}/clinic
                    """),
                ClinicMessages.TemplateVersion)
            : PlannedNotification.Skip(toClinic, NotificationChannel.Email, ClinicMessages.NotConfirmed));
        return planned;
    }
}

/// <summary>Tells a clinic what an admin decided. The reason is in the email only, because an SMS is short.</summary>
public sealed class ClinicDecidedPlanner(IClinicRepository clinics, IStaffUserRepository staff, IAppInfo app) : INotificationPlanner
{
    public string EventType => ClinicEvents.DecidedEvent;

    public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken)
    {
        if (await clinics.ReadAsync(ids[ClinicEvents.ClinicId], cancellationToken) is not { } clinic)
        {
            return [];
        }

        // A newer decision has its own message. After a rejection the clinic may be PENDING again, or it has closed.
        var action = clinic.LastDecision?.Action;
        if (action is null || clinic.LastDecision!.Id != ids[ClinicEvents.DecisionId] || clinic.Status != StatusAfter(action.Value))
        {
            return SkipAll(clinic, ClinicMessages.Changed);
        }

        // Nobody has proved that this email belongs to the clinic.
        if (!await staff.HasAcceptedInvitationAsync(clinic.Email, clinic.Id, cancellationToken))
        {
            return SkipAll(clinic, ClinicMessages.NotConfirmed);
        }

        var (template, subject, text, sms) = Write(action.Value, clinic.Profile.Name, clinic.StatusReason);
        var recipient = new Recipient(RecipientType.Clinic, clinic.Id);
        var email = PlannedNotification.Send(
            recipient, NotificationChannel.Email, ClinicMessages.Email(clinic.Email, template, subject, text), ClinicMessages.TemplateVersion);

        // The admin checks the phone for the approval, so before that it can be the number of a stranger.
        if (sms is null)
        {
            return [email];
        }

        return
        [
            email,
            // A clinic cannot give the consent whatsapp_messages, so its phone always gets an SMS.
            PlannedNotification.Send(
                recipient,
                NotificationChannel.Sms,
                new OutgoingMessage { To = clinic.Profile.Phone, Template = template, Locale = ClinicMessages.Locale, Text = sms },
                ClinicMessages.TemplateVersion),
        ];
    }

    private static ClinicStatus StatusAfter(ClinicAction action) => action switch
    {
        ClinicAction.Reject => ClinicStatus.Rejected,
        ClinicAction.Suspend => ClinicStatus.Suspended,
        _ => ClinicStatus.Active,
    };

    private static PlannedNotification[] SkipAll(Clinic clinic, string reason)
    {
        var recipient = new Recipient(RecipientType.Clinic, clinic.Id);
        return
        [
            PlannedNotification.Skip(recipient, NotificationChannel.Email, reason),
            PlannedNotification.Skip(recipient, NotificationChannel.Sms, reason),
        ];
    }

    private (string Template, string Subject, string Text, string? Sms) Write(ClinicAction action, string name, string? reason)
    {
        var link = $"{app.PublicUrl}/clinic";
        return action switch
        {
            ClinicAction.Approve => (
                "clinic_approved",
                $"{name} is now live",
                $"""
                Hello,

                your clinic is approved and people can find it. Next step: add your doctors and their timings.
                {link}
                """,
                $"{name} is approved and people can find it. Add your doctors: {link}"),
            ClinicAction.Reject => (
                "clinic_rejected",
                $"{name} needs a small correction",
                $"""
                Hello,

                we could not approve the clinic yet. Reason: {reason}
                Correct it here and send it again:
                {link}
                """,
                null),
            ClinicAction.Suspend => (
                "clinic_suspended",
                $"{name} is suspended",
                $"""
                Hello,

                people cannot find your clinic at the moment. Reason: {reason}
                See the details here:
                {link}
                """,
                $"{name} is suspended and people cannot find it. See the reason: {link}"),
            ClinicAction.Restore => (
                "clinic_restored",
                $"{name} is live again",
                $"""
                Hello,

                your clinic is no longer suspended, and people can find it again.
                {link}
                """,
                $"{name} is live again: {link}"),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown decision."),
        };
    }
}

internal static class ClinicMessages
{
    public const string Changed = "CLINIC_CHANGED";
    public const string NotConfirmed = "EMAIL_NOT_CONFIRMED";

    // The texts move to the templates of NOTIF-03, with the other languages.
    public const int TemplateVersion = 1;
    public const string Locale = "en";

    public static OutgoingMessage Email(string to, string template, string subject, string text) =>
        new() { To = to, Template = template, Locale = Locale, Subject = subject, Text = text };
}
