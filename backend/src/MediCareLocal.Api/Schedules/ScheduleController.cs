using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Schedules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Schedules;

/// <summary>When a doctor sits at a clinic. A doctor and a clinic reach only the links between them.</summary>
[ApiController]
[Route("api/v1")]
[Tags("schedule")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ScheduleController : ControllerBase
{
    [HttpGet("affiliations/{affiliationId}/templates", Name = "getWeeklyPattern")]
    [Authorize(Policies.DoctorOrClinicStaff)]
    [ProducesResponseType<SessionTemplateModel[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SessionTemplateModel[]>> GetPattern(
        string affiliationId, [FromServices] IScheduleRepository schedules, CancellationToken cancellationToken) =>
        await schedules.ReadPatternAsync(affiliationId, cancellationToken) is { } pattern
            ? pattern.Templates.Select(SessionTemplateModel.From).ToArray()
            : NotFound();

    [HttpPut("affiliations/{affiliationId}/templates", Name = "setWeeklyPattern")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Schedule)]
    [ProducesResponseType<SessionTemplateModel[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SessionTemplateModel[]>> SetPattern(
        string affiliationId,
        SessionTemplateModel[] templates,
        [FromServices] SetWeeklyPatternHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            affiliationId, [.. templates.Select(template => template?.ToInput()!)], cancellationToken);
        return result.IsSuccess ? result.Value.Select(SessionTemplateModel.From).ToArray() : new ErrorResult(result.Error);
    }

    [HttpGet("affiliations/{affiliationId}/days-off", Name = "listDaysOff")]
    [Authorize(Policies.DoctorOrClinicStaff)]
    [ProducesResponseType<DateOnly[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DateOnly[]>> ListDaysOff(
        string affiliationId, [FromServices] IScheduleRepository schedules, CancellationToken cancellationToken) =>
        await schedules.ReadPatternAsync(affiliationId, cancellationToken) is { } pattern
            ? pattern.DaysOff.Order().ToArray()
            : NotFound();

    [HttpPut("affiliations/{affiliationId}/days-off/{date}", Name = "addDayOff")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Schedule)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> AddDayOff(
        string affiliationId, DateOnly date, [FromServices] SetDayOffHandler handler, CancellationToken cancellationToken) =>
        SetDayOff(affiliationId, date, isOff: true, handler, cancellationToken);

    [HttpDelete("affiliations/{affiliationId}/days-off/{date}", Name = "removeDayOff")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Schedule)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> RemoveDayOff(
        string affiliationId, DateOnly date, [FromServices] SetDayOffHandler handler, CancellationToken cancellationToken) =>
        SetDayOff(affiliationId, date, isOff: false, handler, cancellationToken);

    [HttpGet("sessions", Name = "listSessions")]
    [Authorize(Policies.DoctorOrClinicStaff)]
    [ProducesResponseType<VisitSessionResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VisitSessionResponse[]>> List(
        [FromQuery, BindRequired] DateOnly from,
        [FromQuery, BindRequired] DateOnly to,
        [FromServices] ListSessionsHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(from, to, cancellationToken);
        return result.IsSuccess ? result.Value.Select(VisitSessionResponse.From).ToArray() : new ErrorResult(result.Error);
    }

    [HttpPost("sessions", Name = "createSession")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Schedule)]
    [ProducesResponseType<VisitSessionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<VisitSessionResponse>> Create(
        CreateSessionRequest request, [FromServices] CreateSessionHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, VisitSessionResponse.From(result.Value, bookedCount: 0))
            : new ErrorResult(result.Error);
    }

    [HttpGet("sessions/{sessionId}/change-preview", Name = "previewSessionChange")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [ProducesResponseType<SessionChangePreview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SessionChangePreview>> PreviewChange(
        string sessionId, [FromServices] PreviewSessionChangeHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(sessionId, cancellationToken);
        return result.IsSuccess ? result.Value : new ErrorResult(result.Error);
    }

    [HttpPost("sessions/{sessionId}/cancel", Name = "cancelSession")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Schedule)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> CancelSession(
        string sessionId, [FromServices] CancelSessionHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(sessionId, cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }

    private async Task<IActionResult> SetDayOff(
        string affiliationId, DateOnly date, bool isOff, SetDayOffHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(affiliationId, date, isOff, cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }
}
