using System.ComponentModel.DataAnnotations;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;

namespace MediCareLocal.IntegrationTests;

/// <summary>Stands in for real endpoints. It exists in the tests only.</summary>
[ApiController]
[AllowAnonymous]
[Route("probe")]
public sealed partial class ProbeController(ILogger<ProbeController> logger) : ControllerBase
{
    [HttpGet("throw")]
    public IActionResult Throw() => throw new InvalidOperationException("Broken, name: Asha Rao, phone: +919876543210");

    [HttpGet("fail")]
    public IActionResult Fail() => new ErrorResult(new Error(ErrorCode.SlotUnavailable, "The slot is taken."));

    [HttpGet("missing")]
    public IActionResult Missing() => NotFound();

    [HttpPost("patient")]
    public async Task<IActionResult> Save(PatientInput input, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await unitOfWork.RunAsync(
            (transaction, _) =>
            {
                transaction.Audit(new AuditEntry("PATIENT_CREATED", "patient", "65f0c0ffee65f0c0ffee65f0", "name", "phone"));
                return Task.FromResult(Result.Success());
            },
            cancellationToken);
        LogSaved(input, input.Name, input.Phone, input.Email);
        return NoContent();
    }

    [HttpGet("search")]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    public IActionResult Search() => NoContent();

    [LoggerMessage(Level = LogLevel.Information, Message = "Saved {Input}, {Name}, {Phone}, {Email}")]
    private partial void LogSaved(PatientInput input, string name, string phone, string email);
}

public sealed record PatientInput([Required, MaxLength(20)] string Name, [Required] string Phone, [Required] string Email);
