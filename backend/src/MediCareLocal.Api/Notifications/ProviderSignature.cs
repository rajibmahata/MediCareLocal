using MediCareLocal.Application.Notifications;
using Microsoft.AspNetCore.Authorization;

namespace MediCareLocal.Api.Notifications;

/// <summary>The request is signed by the messaging provider.</summary>
internal sealed class ProviderSignature : IAuthorizationRequirement;

/// <summary>Checks the signature of the raw bytes, before anything reads them as JSON.</summary>
internal sealed class ProviderSignatureHandler(IMessagingWebhook webhook) : AuthorizationHandler<ProviderSignature>
{
    /// <summary>Anyone can call the address, so a body never takes more memory than this.</summary>
    private const int MaxBytes = 256 * 1024;

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ProviderSignature requirement)
    {
        if (context.Resource is HttpContext { Request: var request }
            && request.Headers[webhook.SignatureHeader] is [{ Length: > 0 } signature]
            && webhook.LooksSigned(signature)
            && await ReadAsync(request) is { } body
            && webhook.IsSigned(signature, body))
        {
            context.Succeed(requirement);
        }
    }

    /// <summary>The whole body, or nothing when it is too large. The controller can read it again.</summary>
    private static async Task<byte[]?> ReadAsync(HttpRequest request)
    {
        if (request.ContentLength > MaxBytes)
        {
            return null;
        }

        request.EnableBuffering(bufferThreshold: MaxBytes + 1);

        // One byte more than announced or allowed, so that a longer body shows.
        var buffer = new byte[(request.ContentLength ?? MaxBytes) + 1];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, request.HttpContext.RequestAborted);
        request.Body.Position = 0;
        return length == buffer.Length ? null : buffer[..length];
    }
}
