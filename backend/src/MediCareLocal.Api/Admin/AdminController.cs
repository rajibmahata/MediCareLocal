using System.Text.Json.Serialization;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Admin;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Admin;

/// <summary>The accounts of the admins, which only a root admin manages.</summary>
[ApiController]
[Route("api/v1/admin/admins")]
[Tags("admin")]
[Authorize(Policies.RootAdmin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController : ControllerBase
{
    [HttpGet(Name = "listAdmins")]
    [ProducesResponseType<AdminResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminResponse[]>> List([FromServices] IStaffUserRepository staff, CancellationToken cancellationToken) =>
        (await staff.ReadAdminsAsync(cancellationToken)).Select(AdminResponse.From).ToArray();

    [HttpPost(Name = "createAdmin")]
    [EnableRateLimiting(RateLimitPolicies.AdminInvitation)]
    [ProducesResponseType<AdminResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AdminResponse>> Create(
        CreateAdminRequest request, [FromServices] CreateAdminHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CreateAdmin(request.Email, request.Permissions.ToNames()), cancellationToken);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, AdminResponse.From(result.Value))
            : new ErrorResult(result.Error);
    }

    [HttpPatch("{adminId}", Name = "updateAdmin")]
    [ProducesResponseType<AdminResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminResponse>> Update(
        string adminId, UpdateAdminRequest request, [FromServices] UpdateAdminHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new UpdateAdmin(adminId, request.Permissions?.ToNames(), request.Active), cancellationToken);
        return result.IsSuccess ? AdminResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpPost("{adminId}/totp-reset", Name = "resetAdminTotp")]
    [EnableRateLimiting(RateLimitPolicies.Recovery)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetTotp(
        string adminId, [FromServices] ResetTotpHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAdminAsync(adminId, cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }
}

/// <summary>Help for doctors and the staff of clinics.</summary>
[ApiController]
[Route("api/v1/admin/staff")]
[Tags("admin")]
[Authorize(Policies.AdminSupport)]
public sealed class StaffAdminController : ControllerBase
{
    [HttpPost("totp-reset", Name = "resetStaffTotp")]
    [EnableRateLimiting(RateLimitPolicies.Recovery)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetTotp(
        ResetStaffTotpRequest request, [FromServices] ResetTotpHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ResetStaffTotp(request.Email), cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }
}

public sealed record CreateAdminRequest(string Email, AdminRight[] Permissions);

/// <summary>A field that is missing stays as it is.</summary>
public sealed record UpdateAdminRequest(AdminRight[]? Permissions = null, bool? Active = null);

public sealed record ResetStaffTotpRequest(string Email);

public sealed record AdminResponse(
    string Id,
    string Email,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<AdminRole>))] AdminRole Role,
    AdminRight[] Permissions,
    bool Active,
    bool HasPassword,
    bool HasTotp)
{
    internal static AdminResponse From(StaffUser admin) => new(
        admin.Id,
        admin.Email,
        admin.Role == UserRole.RootAdmin ? AdminRole.RootAdmin : AdminRole.Admin,
        admin.Scope.Permissions.ToRights(),
        !admin.IsSuspended,
        admin.PasswordHash is not null,
        admin.HasTotp);
}

public enum AdminRole
{
    Admin,
    RootAdmin,
}
