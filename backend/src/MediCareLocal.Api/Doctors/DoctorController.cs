using System.ComponentModel.DataAnnotations;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Doctors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Doctors;

/// <summary>The doctors of a clinic, and what a doctor sees and changes. The clinic and the doctor always come from the token.</summary>
[ApiController]
[Route("api/v1")]
[Tags("doctors")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DoctorController : ControllerBase
{
    // A little more than the largest certificate, so that one that is just too large gets a clear answer. Nginx has
    // the same limit. The whole file stays in memory, because a temporary file would not be encrypted.
    private const int LargestUploadBytes = 6 * 1024 * 1024;

    [HttpGet("clinic/doctors", Name = "listClinicDoctors")]
    [Authorize(Policies.ClinicStaff)]
    [ProducesResponseType<ClinicDoctorResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClinicDoctorResponse[]>> ListOfClinic(
        [FromServices] IDoctorRepository doctors, CancellationToken cancellationToken) =>
        (await doctors.ReadOfClinicAsync(cancellationToken)).Select(ClinicDoctorResponse.From).ToArray();

    [HttpPost("clinic/doctors", Name = "addDoctor")]
    [Authorize(Policies.ClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Invitation)]
    [ProducesResponseType<DoctorResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<DoctorResponse>> Add(
        AddDoctorRequest request, [FromServices] AddDoctorHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        if (!result.IsSuccess)
        {
            return new ErrorResult(result.Error);
        }

        return result.Value is { } doctor
            ? StatusCode(StatusCodes.Status201Created, DoctorResponse.From(doctor))
            : Accepted();
    }

    [HttpPut("clinic/doctors/{doctorId}/certificate", Name = "uploadCertificate")]
    [Authorize(Policies.ClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Upload)]
    [RequestSizeLimit(LargestUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LargestUploadBytes, MemoryBufferThreshold = LargestUploadBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> UploadCertificate(
        string doctorId, [Required] IFormFile file, [FromServices] UploadCertificateHandler handler, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, cancellationToken);
        var result = await handler.HandleAsync(doctorId, content.GetBuffer().AsMemory(0, (int)content.Length), cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }

    [HttpGet("doctor", Name = "getOwnDoctor")]
    [Authorize(Policies.Doctor)]
    [ProducesResponseType<OwnDoctorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OwnDoctorResponse>> Get(
        [FromServices] IDoctorRepository doctors, CancellationToken cancellationToken) =>
        await doctors.ReadOwnAsync(cancellationToken) is { } doctor ? OwnDoctorResponse.From(doctor) : NotFound();

    [HttpPatch("doctor", Name = "updateOwnDoctor")]
    [Authorize(Policies.Doctor)]
    [ProducesResponseType<OwnDoctorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OwnDoctorResponse>> Update(
        UpdateDoctorRequest request, [FromServices] UpdateOwnDoctorHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return result.IsSuccess ? OwnDoctorResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpPut("doctor/registration", Name = "correctRegistration")]
    [Authorize(Policies.Doctor)]
    [EnableRateLimiting(RateLimitPolicies.Correction)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<OwnDoctorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OwnDoctorResponse>> CorrectRegistration(
        CorrectRegistrationRequest request, [FromServices] CorrectRegistrationHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return result.IsSuccess ? OwnDoctorResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpGet("doctor/affiliations", Name = "listAffiliations")]
    [Authorize(Policies.Doctor)]
    [ProducesResponseType<AffiliationResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AffiliationResponse[]>> ListAffiliations(
        [FromServices] IAffiliationRepository affiliations, CancellationToken cancellationToken) =>
        (await affiliations.ReadOfDoctorAsync(cancellationToken)).Select(AffiliationResponse.From).ToArray();

    [HttpPost("doctor/affiliations/{affiliationId}/decision", Name = "decideAffiliation")]
    [Authorize(Policies.Doctor)]
    [ProducesResponseType<AffiliationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AffiliationResponse>> DecideAffiliation(
        string affiliationId,
        DecideAffiliationRequest request,
        [FromServices] DecideAffiliationHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(affiliationId, request.Accept, cancellationToken);
        return result.IsSuccess ? AffiliationResponse.From(result.Value) : new ErrorResult(result.Error);
    }
}
