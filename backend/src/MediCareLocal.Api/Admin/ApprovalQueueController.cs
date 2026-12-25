using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Clinics;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Admin;
using MediCareLocal.Application.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Admin;

/// <summary>The clinics and doctors that wait for an admin.</summary>
[ApiController]
[Route("api/v1/admin/queue")]
[Tags("admin")]
[Authorize(Policies.AdminApprove)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ApprovalQueueController : ControllerBase
{
    [HttpGet(Name = "getApprovalQueue")]
    [ProducesResponseType<ApprovalQueueResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApprovalQueueResponse>> Read(
        [FromServices] ReadApprovalQueueHandler handler,
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery][Range(1, 50, ErrorMessage = "1 to 50.")] int limit = 20)
    {
        var result = await handler.HandleAsync(cursor, limit, cancellationToken);
        return result.IsSuccess ? ApprovalQueueResponse.From(result.Value) : new ErrorResult(result.Error);
    }
}

public sealed record ApprovalQueueResponse(ApprovalItemResponse[] Items, string? NextCursor)
{
    internal static ApprovalQueueResponse From(QueuePage page) => new([.. page.Items.Select(ApprovalItemResponse.From)], page.NextCursor);
}

/// <summary>Why an approval is refused now, with the names of the errors that it would give.</summary>
[JsonConverter(typeof(UpperSnakeCaseEnum<ApprovalBlocker>))]
public enum ApprovalBlocker
{
    OwnerNotConfirmed,
    DoctorNotConfirmed,
    CertificateMissing,
}

public sealed record ApprovalItemResponse(
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<ApprovalType>))] ApprovalType Type,
    string Id,
    string Name,
    DateTime SubmittedAt,
    bool Overdue,
    string[] Warnings,
    ApprovalBlocker[] Blockers)
{
    internal static ApprovalItemResponse From(QueueItem item) => new(
        item.Waiting.Type,
        item.Waiting.Id,
        item.Waiting.Name,
        item.Waiting.SubmittedAt,
        item.IsOverdue,
        item.Waiting.Type == ApprovalType.Clinic ? ClinicResponse.WarningsOf(item.Waiting.PinDistanceKm) : [],
        [.. item.Blockers.Select(ToBlocker)]);

    private static ApprovalBlocker ToBlocker(ErrorCode code) => code switch
    {
        ErrorCode.OwnerNotConfirmed => ApprovalBlocker.OwnerNotConfirmed,
        ErrorCode.DoctorNotConfirmed => ApprovalBlocker.DoctorNotConfirmed,
        ErrorCode.CertificateMissing => ApprovalBlocker.CertificateMissing,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "This error does not block an approval."),
    };
}
