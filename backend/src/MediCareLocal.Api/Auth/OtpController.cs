using System.Text.Json.Serialization;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Auth;

/// <summary>Login of patients with a code on their phone.</summary>
[ApiController]
[Route("api/v1/auth/otp")]
[Tags("auth")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Otp)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OtpController : ControllerBase
{
    [HttpPost(Name = "requestOtp")]
    [ProducesResponseType<OtpRequestedResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public new async Task<ActionResult<OtpRequestedResponse>> Request(
        OtpRequest request, [FromServices] RequestOtpHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RequestOtp(request.Phone), cancellationToken);
        return result.IsSuccess
            ? Accepted(new OtpRequestedResponse(result.Value.ChallengeId, result.Value.ExpiresAt))
            : new ErrorResult(result.Error);
    }

    [HttpPost("verify", Name = "verifyOtp")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SessionResponse>> Verify(
        OtpVerifyRequest request, [FromServices] VerifyOtpHandler handler, CancellationToken cancellationToken)
    {
        var profile = request.Profile is { } p
            ? new NewPatient(p.Name, p.Email, p.AdultConfirmed, p.NoticeVersion, p.WhatsappConsent, p.Locale)
            : null;
        var result = await handler.HandleAsync(new VerifyOtp(request.ChallengeId, request.Code, profile), cancellationToken);
        return result.IsSuccess ? SessionCookie.Write(Response, result.Value) : new ErrorResult(result.Error);
    }
}

public sealed record OtpRequest(string Phone);

public sealed record OtpRequestedResponse(string ChallengeId, DateTime ExpiresAt);

public sealed record OtpVerifyRequest(string ChallengeId, string Code, OtpProfile? Profile = null);

public sealed record OtpProfile(
    string Name,
    string Email,
    bool AdultConfirmed,
    string NoticeVersion,
    bool WhatsappConsent = false,
    [property: JsonConverter(typeof(LowerCaseEnum<Locale>))] Locale Locale = Locale.En);

/// <summary>The answer to every login.</summary>
public sealed record SessionResponse(
    string AccessToken, DateTime ExpiresAt, [property: JsonConverter(typeof(UpperSnakeCaseEnum<UserRole>))] UserRole Role)
{
    internal static SessionResponse From(AccessToken token) => new(token.Token, token.ExpiresAt, token.Role);
}
