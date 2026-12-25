using System.Text.Json.Nodes;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Notifications;

/// <summary>The messaging provider tells us here whether a message arrived.</summary>
[ApiController]
[Route("api/v1/webhooks/messaging")]
[Tags("admin")]
[Authorize(Policies.ProviderSignature)]
public sealed class MessagingWebhookController(IMessagingWebhook webhook, IDeliveryReports reports) : ControllerBase
{
    [HttpPost(Name = "messagingWebhook")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Receive([FromBody] JsonObject body, CancellationToken cancellationToken)
    {
        foreach (var report in webhook.Read(body))
        {
            await reports.SaveAsync(report, cancellationToken);
        }

        return NoContent();
    }
}
