using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Application.Doctors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Doctors;

/// <summary>What an admin does with doctors. The policy is the only check, because an admin reaches every doctor.</summary>
[ApiController]
[Route("api/v1/admin/doctors/{doctorId}")]
[Tags("admin")]
[Authorize(Policies.AdminApprove)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DoctorAdminController : ControllerBase
{
    [HttpGet(Name = "reviewDoctor")]
    [ProducesResponseType<DoctorReviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DoctorReviewResponse>> Review(
        string doctorId, [FromServices] ReviewDoctorHandler handler, CancellationToken cancellationToken) =>
        await handler.HandleAsync(doctorId, cancellationToken) is { } review ? DoctorReviewResponse.From(review) : NotFound();

    [HttpPost("decision", Name = "decideDoctor")]
    [ProducesResponseType<DoctorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DoctorResponse>> Decide(
        string doctorId, DoctorDecisionRequest request, [FromServices] DecideDoctorHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new DecideDoctor(doctorId, request.Action, request.Reason, request.ReviewVersion), cancellationToken);
        return result.IsSuccess ? DoctorResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    /// <summary>Always as a download of unknown type, so that a browser never runs what is in the file.</summary>
    [HttpGet("certificate", Name = "viewCertificate")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, "application/octet-stream")]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ViewCertificate(
        string doctorId, [FromServices] ViewCertificateHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(doctorId, cancellationToken);
        return result.IsSuccess ? File(result.Value, "application/octet-stream", "certificate") : new ErrorResult(result.Error);
    }
}
