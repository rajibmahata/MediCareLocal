using MediCareLocal.Application.Notifications;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>Tells a doctor that a clinic wants to work with them: by email, and by SMS when there is a number.</summary>
public sealed class AffiliationRequestedPlanner(IAffiliationRepository affiliations, IAppInfo app) : INotificationPlanner
{
    // The texts move to the templates of NOTIF-03, with the other languages.
    private const int TemplateVersion = 1;
    private const string Template = "affiliation_requested";

    public string EventType => AddDoctorHandler.RequestedEvent;

    public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
        IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken)
    {
        if (await affiliations.ReadRequestAsync(ids[AddDoctorHandler.AffiliationId], cancellationToken) is not { } request)
        {
            return [];
        }

        var doctor = new Recipient(RecipientType.Doctor, request.StaffUserId);
        var skipReason = request.DoctorStatus == VerificationStatus.Closed ? "ACCOUNT_CLOSED"
            : request.Status != AffiliationStatus.Requested ? "REQUEST_ANSWERED"
            : null;
        var email = Plan(doctor, NotificationChannel.Email, skipReason, request.Email, $"{request.ClinicName} asks to work with you", $"""
            Hello,

            {request.ClinicName} wants to add you to its doctors on {app.ProductName}. Log in to accept or refuse:
            {app.PublicUrl}

            Until you accept, patients do not see you at this clinic.
            """);
        return request.Phone is { } phone
            ? [email, Plan(doctor, NotificationChannel.Sms, skipReason, phone, subject: null,
                $"{request.ClinicName} asks to add you to its doctors on {app.ProductName}. Accept or refuse: {app.PublicUrl}")]
            : [email];
    }

    private static PlannedNotification Plan(
        Recipient doctor, NotificationChannel channel, string? skipReason, string to, string? subject, string text) =>
        skipReason is not null
            ? PlannedNotification.Skip(doctor, channel, skipReason)
            : PlannedNotification.Send(
                doctor,
                channel,
                new OutgoingMessage { To = to, Template = Template, Locale = nameof(Locale.En).ToLowerInvariant(), Subject = subject, Text = text },
                TemplateVersion);
}
