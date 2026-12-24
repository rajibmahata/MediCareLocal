using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain.Clinics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Clinics;

/// <summary>Registration of a clinic, and its own profile. The clinic always comes from the token.</summary>
[ApiController]
[Route("api/v1")]
[Tags("clinics")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ClinicController : ControllerBase
{
    [HttpPost("clinics", Name = "registerClinic")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Invitation)]
    [ProducesResponseType<ClinicResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ClinicResponse>> Register(
        RegisterClinicRequest request, [FromServices] RegisterClinicHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return result.IsSuccess
            ? CreatedAtRoute("getOwnClinic", ClinicResponse.From(result.Value))
            : new ErrorResult(result.Error);
    }

    [HttpGet("clinic", Name = "getOwnClinic")]
    [Authorize(Policies.ClinicStaff)]
    [ProducesResponseType<ClinicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClinicResponse>> Get(
        [FromServices] IClinicRepository clinics, CancellationToken cancellationToken) =>
        await clinics.ReadOwnAsync(cancellationToken) is { } clinic ? ClinicResponse.From(clinic) : NotFound();

    [HttpPatch("clinic", Name = "updateOwnClinic")]
    [Authorize(Policies.ClinicAdmin)]
    [ProducesResponseType<ClinicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ClinicResponse>> Update(
        UpdateClinicRequest request, [FromServices] UpdateOwnClinicHandler handler, CancellationToken cancellationToken) =>
        Answer(await handler.HandleAsync(request.ToCommand(), cancellationToken));

    [HttpPost("clinic/resubmit", Name = "resubmitClinic")]
    [Authorize(Policies.ClinicAdmin)]
    [ProducesResponseType<ClinicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClinicResponse>> Resubmit(
        [FromServices] ResubmitClinicHandler handler, CancellationToken cancellationToken) =>
        Answer(await handler.HandleAsync(cancellationToken));

    [HttpPost("clinic/staff", Name = "inviteFrontDesk")]
    [Authorize(Policies.ClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Invitation)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> InviteFrontDesk(
        InviteFrontDeskRequest request, [FromServices] InviteFrontDeskHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new InviteFrontDesk(request.Email), cancellationToken);
        return result.IsSuccess ? Accepted() : new ErrorResult(result.Error);
    }

    private static ActionResult<ClinicResponse> Answer(Result<Clinic> result) =>
        result.IsSuccess ? ClinicResponse.From(result.Value) : new ErrorResult(result.Error);
}
