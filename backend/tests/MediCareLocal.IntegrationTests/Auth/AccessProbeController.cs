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

    [HttpGet("doctor")]
    [Authorize(Policies.Doctor)]
    public Actor Doctor() => caller.Actor;

    [HttpGet("clinicAdmin")]
    [Authorize(Policies.ClinicAdmin)]
    public Actor ClinicAdmin() => caller.Actor;

    [HttpGet("clinicStaff")]
    [Authorize(Policies.ClinicStaff)]
    public Actor ClinicStaff() => caller.Actor;

    [HttpGet("doctorOrClinicAdmin")]
    [Authorize(Policies.DoctorOrClinicAdmin)]
    public Actor DoctorOrClinicAdmin() => caller.Actor;

    [HttpGet("doctorOrClinicStaff")]
    [Authorize(Policies.DoctorOrClinicStaff)]
    public Actor DoctorOrClinicStaff() => caller.Actor;

    [HttpGet("patientOrClinicStaff")]
    [Authorize(Policies.PatientOrClinicStaff)]
    public Actor PatientOrClinicStaff() => caller.Actor;

    [HttpGet("rootAdmin")]
    [Authorize(Policies.RootAdmin)]
    public Actor RootAdmin() => caller.Actor;

    [HttpGet("admin.audit")]
    [Authorize(Policies.AdminAudit)]
    public Actor AdminAudit() => caller.Actor;
}
