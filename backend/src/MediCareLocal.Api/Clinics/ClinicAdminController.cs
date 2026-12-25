using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Admin;
using MediCareLocal.Application.Clinics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Clinics;

/// <summary>What an admin does with clinics. The policy is the only check, because an admin reaches every clinic.</summary>
[ApiController]
[Route("api/v1/admin/clinics")]
[Tags("admin")]
[Authorize(Policies.AdminApprove)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ClinicAdminController : ControllerBase
{
    [HttpPost(Name = "adminCreateClinic")]
    [EnableRateLimiting(RateLimitPolicies.AdminInvitation)]
    [ProducesResponseType<ClinicResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ClinicResponse>> Create(
        AdminCreateClinicRequest request, [FromServices] AdminCreateClinicHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, ClinicResponse.From(result.Value))
            : new ErrorResult(result.Error);
    }

    [HttpGet("{clinicId}", Name = "reviewClinic")]
    [ProducesResponseType<ClinicReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClinicReviewResponse>> Review(
        string clinicId, [FromServices] ReviewClinicHandler handler, CancellationToken cancellationToken) =>
        await handler.HandleAsync(clinicId, cancellationToken) is { } review ? ClinicReviewResponse.From(review) : NotFound();

    [HttpPost("{clinicId}/decision", Name = "decideClinic")]
    [ProducesResponseType<ClinicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ClinicResponse>> Decide(
        string clinicId, DecisionRequest request, [FromServices] DecideClinicHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new DecideClinic(clinicId, request.Action, request.Reason), cancellationToken);
        return result.IsSuccess ? ClinicResponse.From(result.Value) : new ErrorResult(result.Error);
    }
}
