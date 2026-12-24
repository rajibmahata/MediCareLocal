using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Settings;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Admin;

/// <summary>The settings that an admin can change while the platform runs.</summary>
[ApiController]
[Route("api/v1")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SettingsController : ControllerBase
{
    [HttpGet("admin/settings", Name = "getSettings")]
    [Tags("admin")]
    [Authorize(Policies.AdminSettings)]
    [ProducesResponseType<SettingsBody>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SettingsBody>> Get([FromServices] ISettings settings, CancellationToken cancellationToken) =>
        SettingsBody.From(await settings.ReadAsync(cancellationToken));

    [HttpPatch("admin/settings", Name = "updateSettings")]
    [Tags("admin")]
    [Authorize(Policies.AdminSettings)]
    [ProducesResponseType<SettingsBody>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SettingsBody>> Update(
        SettingsBody request, [FromServices] UpdateSettingsHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new UpdateSettings(request.HoldMinutes, request.HideLimit, request.MaxUpcomingBookings, request.Locales), cancellationToken);
        return result.IsSuccess ? SettingsBody.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpGet("public/settings", Name = "getPublicSettings")]
    [Tags("search")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    [ProducesResponseType<PublicSettingsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicSettingsResponse>> GetPublic([FromServices] ISettings settings, CancellationToken cancellationToken) =>
        new PublicSettingsResponse([.. (await settings.ReadAsync(cancellationToken)).Locales]);
}

/// <summary>In a request, a field that is missing stays as it is. An answer has all of them.</summary>
public sealed record SettingsBody(
    int? HoldMinutes = null, int? HideLimit = null, int? MaxUpcomingBookings = null, Locale[]? Locales = null)
{
    internal static SettingsBody From(PlatformSettings settings) =>
        new(settings.HoldMinutes, settings.HideLimit, settings.MaxUpcomingBookings, [.. settings.Locales]);
}

public sealed record PublicSettingsResponse(Locale[] Locales);
