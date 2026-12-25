using MediCareLocal.Application.Notifications;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>The email with the link of an invitation.</summary>
public sealed class StaffInvitedPlanner(IStaffLinkRepository links, StaffLinkToken linkToken, IAppInfo app, TimeProvider time)
    : StaffLinkPlanner(links, linkToken, time)
{
    public override string EventType => StaffInvitations.InvitedEvent;

    protected override string Template => "staff_invited";

    protected override (string Subject, string Text) Write(string address) => (
        $"Your {app.ProductName} account",
        $"""
        Hello,

        you are invited to work with {app.ProductName}. Choose your password here:
        {address}

        The link works once, for 72 hours. After that, ask for a new invitation.
        If you did not expect this email, ignore it.
        """);
}

/// <summary>The email with the link for a new password.</summary>
public sealed class PasswordResetPlanner(IStaffLinkRepository links, StaffLinkToken linkToken, IAppInfo app, TimeProvider time)
    : StaffLinkPlanner(links, linkToken, time)
{
    public override string EventType => RequestPasswordResetHandler.RequestedEvent;

    protected override string Template => "password_reset";

    protected override (string Subject, string Text) Write(string address) => (
        $"A new password for {app.ProductName}",
        $"""
        Hello,

        choose a new password here:
        {address}

        The link works once, for 1 hour. If you did not ask for it, ignore this email. Your password stays as it is.
        """);
}

/// <summary>The email after an admin has removed a lost authenticator app.</summary>
public sealed class TotpResetPlanner(IStaffLinkRepository links, StaffLinkToken linkToken, IAppInfo app, TimeProvider time)
    : StaffLinkPlanner(links, linkToken, time)
{
    public override string EventType => StaffTotpReset.ResetEvent;

    protected override string Template => "totp_reset";

    protected override (string Subject, string Text) Write(string address) => (
        $"Set up your {app.ProductName} login again",
        $"""
        Hello,

        an admin has removed the authenticator app from your account. Your old password has ended too. Choose a new one here:
        {address}

        After that, log in and set up the authenticator app again. The link works once, for 1 hour. If it is too old,
        ask for a new password on the login page. If you did not ask for this, choose a new password anyway and tell us.
        """);
}

public abstract class StaffLinkPlanner(IStaffLinkRepository links, StaffLinkToken linkToken, TimeProvider time) : INotificationPlanner
{
    // The texts move to the templates of NOTIF-03, with the other languages.
    private const int TemplateVersion = 1;

    public abstract string EventType { get; }

    protected abstract string Template { get; }

    public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken)
    {
        // Nobody has the email of this password reset, or the link is long over.
        if (await links.ReadAsync(ids[StaffInvitations.LinkId], cancellationToken) is not { } found)
        {
            return [];
        }

        var recipient = new Recipient(TypeOf(found.Role), found.Link.StaffUserId!);
        if (!found.Link.IsOpen(time.GetUtcNow().UtcDateTime))
        {
            return [PlannedNotification.Skip(recipient, NotificationChannel.Email, "LINK_ENDED")];
        }

        var (subject, text) = Write(linkToken.AddressOf(found.Link.Id));
        var message = new OutgoingMessage
        {
            To = found.Email,
            Template = Template,
            Locale = nameof(Locale.En).ToLowerInvariant(),
            Subject = subject,
            Text = text,
            HoldsSecret = true,
        };
        return [PlannedNotification.Send(recipient, NotificationChannel.Email, message, TemplateVersion)];
    }

    protected abstract (string Subject, string Text) Write(string address);

    private static RecipientType TypeOf(UserRole role) => role switch
    {
        UserRole.Doctor => RecipientType.Doctor,
        UserRole.ClinicAdmin or UserRole.FrontDesk => RecipientType.Clinic,
        _ => RecipientType.Admin,
    };
}
