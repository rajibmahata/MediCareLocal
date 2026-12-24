using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Domain;
using MediCareLocal.Infrastructure.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Auth;

/// <summary>Sends the login code through the SMS sender, which is the fake one outside production.</summary>
internal sealed class OtpSender(
    IEnumerable<INotificationSender> senders, IOptions<MessagingOptions> messaging, IHostEnvironment environment, IConfiguration configuration)
    : IOtpSender
{
    private readonly INotificationSender _sms = senders.Single(sender => sender.Channel == NotificationChannel.Sms);

    public async Task SendAsync(string phone, string code, CancellationToken cancellationToken)
    {
        // The fake sender stores the code as text. In production, where codes are only stored as a
        // hash, the login fails with an error in the log until a real provider is chosen.
        if (environment.IsProduction() && messaging.Value.Provider == MessagingOptions.Fake)
        {
            throw new InvalidOperationException("Login codes need a real SMS provider in production. See D-11 in docs/DECISIONS.md.");
        }

        var product = configuration["App:ProductName"] ?? "MediCareLocal";
        var message = new OutgoingMessage
        {
            To = phone,
            Template = "otp_code",
            Locale = nameof(Locale.En).ToLowerInvariant(),
            Text = $"{code} is your {product} code. It is valid for 5 minutes. Do not share it.",
        };
        var result = await _sms.SendAsync(message, cancellationToken);
        if (result.Status != SendStatus.Sent)
        {
            throw new InvalidOperationException($"The login code was not sent: {result.Error}.");
        }
    }
}
