using MediCareLocal.Api.Errors;
using MediCareLocal.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Auth;

/// <summary>Keeps people logged in, and logs them out.</summary>
/// <remarks>
/// No limit for one address: every open app comes here each 15 minutes, many people share one mobile
/// address, and a refresh token is far too long to guess.
/// </remarks>
[ApiController]
[Route("api/v1/auth")]
[Tags("auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
public sealed class SessionController : ControllerBase
{
    [HttpPost("refresh", Name = "refreshSession")]
    [AllowAnonymous]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SessionResponse>> Refresh(
        [FromServices] RefreshSessionHandler handler, CancellationToken cancellationToken)
    {
        // A refused cookie is not deleted: a login in another tab may have replaced it in the meantime.
        var result = await handler.HandleAsync(new RefreshSession(SessionCookie.Read(Request)), cancellationToken);
        return result.IsSuccess ? SessionCookie.Write(Response, result.Value) : new ErrorResult(result.Error);
    }

    [HttpPost("logout", Name = "logout")]
    [Authorize(Policies.Authenticated)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Logout(
        [FromServices] LogoutHandler handler, CancellationToken cancellationToken, [FromQuery] bool everywhere = false)
    {
        var result = await handler.HandleAsync(new Logout(SessionCookie.Read(Request), everywhere), cancellationToken);
        if (!result.IsSuccess)
        {
            return new ErrorResult(result.Error);
        }

        SessionCookie.Delete(Response);
        return NoContent();
    }
}
