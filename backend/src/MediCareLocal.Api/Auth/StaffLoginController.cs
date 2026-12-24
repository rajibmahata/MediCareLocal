using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Auth;

/// <summary>Login of doctors, clinic staff and admins, and how they get and change their password.</summary>
[ApiController]
[Route("api/v1/auth")]
[Tags("auth")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Login)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
[ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
public sealed class StaffLoginController : ControllerBase
{
    [HttpPost("staff/login", Name = "staffLogin")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionResponse>> Login(
        StaffLoginRequest request, [FromServices] StaffLoginHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new StaffLogin(request.Email, request.Password, request.TotpCode), cancellationToken);
        return result.IsSuccess ? SessionCookie.Write(Response, result.Value) : new ErrorResult(result.Error);
    }

    [HttpPost("staff/totp", Name = "enrolTotp")]
    [ProducesResponseType<TotpResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TotpResponse>> EnrolTotp(
        TotpRequest request, [FromServices] EnrolTotpHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new EnrolTotp(request.Email, request.Password, request.Code), cancellationToken);
        return result.IsSuccess
            ? new TotpResponse(result.Value.OtpauthUri, result.Value.Confirmed)
            : new ErrorResult(result.Error);
    }

    [HttpPost("invitations/accept", Name = "acceptInvitation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> AcceptInvitation(
        AcceptInvitationRequest request, [FromServices] AcceptInvitationHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new AcceptInvitation(request.Token, request.Password), cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }

    [HttpPost("password-reset", Name = "requestPasswordReset")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<ActionResult> RequestPasswordReset(
        PasswordResetRequest request, [FromServices] RequestPasswordResetHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RequestPasswordReset(request.Email), cancellationToken);
        return result.IsSuccess ? Accepted() : new ErrorResult(result.Error);
    }
}

public sealed record StaffLoginRequest(string Email, string Password, string? TotpCode = null);

public sealed record TotpRequest(string Email, string Password, string? Code = null);

/// <param name="OtpauthUri">For the QR code. Empty when the second factor was confirmed.</param>
/// <param name="Confirmed">The second factor is ready.</param>
public sealed record TotpResponse(string? OtpauthUri, bool Confirmed);

public sealed record AcceptInvitationRequest(string Token, string Password);

public sealed record PasswordResetRequest(string Email);
