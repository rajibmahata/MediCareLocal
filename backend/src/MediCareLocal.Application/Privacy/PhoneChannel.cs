using MediCareLocal.Application.Notifications;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <summary>
/// Chooses between WhatsApp and SMS. Every planner asks this just before a message goes out,
/// so a withdrawal counts from the next message.
/// </summary>
public sealed class PhoneChannel(IConsentLookup consents)
{
    public async Task<NotificationChannel> ForPatientAsync(string patientId, CancellationToken cancellationToken) =>
        await consents.IsGrantedAsync(ConsentSubject.Patient, patientId, ConsentPurposes.WhatsappMessages, cancellationToken)
            ? NotificationChannel.Whatsapp
            : NotificationChannel.Sms;
}
