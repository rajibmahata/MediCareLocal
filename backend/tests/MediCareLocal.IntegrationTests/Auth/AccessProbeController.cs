using MediCareLocal.Api.Auth;
using MediCareLocal.Application.Transactions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.IntegrationTests.Auth;

/// <summary>Endpoints with and without a policy. Each answers who the caller is.</summary>
[ApiController]
[Route("access")]
public sealed class AccessProbeController(ICaller caller) : ControllerBase
{
    [HttpGet("forgotten")]
    public Actor Forgotten() => caller.Actor;

    [HttpGet("unnamed")]
    [Authorize]
    public Actor Unnamed() => caller.Actor;

    [HttpGet("public")]
    [AllowAnonymous]
    public Actor Open() => caller.Actor;

    [HttpGet("authenticated")]
    [Authorize(Policies.Authenticated)]
    public Actor Authenticated() => caller.Actor;

    [HttpGet("patient")]
    [Authorize(Policies.Patient)]
    public Actor Patient() => caller.Actor;
}
