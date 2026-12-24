using MediCareLocal.Api.Auth;
using MediCareLocal.Application.Access;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Access;

/// <summary>Stands in for real tenant endpoints: some keep the rules, and the "leaky" ones break them.</summary>
[ApiController]
[Route("tenant-probe")]
public sealed class TenantProbeController(IMongoDatabase database, ICaller caller) : ControllerBase
{
    private static readonly TenantFields<ProbeRecord> Owners = new()
    {
        Patient = record => record.PatientId,
        Doctor = record => record.DoctorId,
        Clinic = record => record.ClinicId,
    };

    private static readonly UpdateDefinition<ProbeRecord> Close = Builders<ProbeRecord>.Update.Set(record => record.Closed, true);

    private readonly IMongoCollection<ProbeRecord> _records = database.GetCollection<ProbeRecord>(ProbeRecord.Collection);

    private FilterDefinition<ProbeRecord> Mine => new TenantFilter(caller).Of(Owners);

    [HttpGet("whose")]
    [AllowAnonymous]
    public Tenant Whose() => caller.Tenant;

    [HttpGet("records/{id}", Name = "probeGet")]
    [Authorize(Policies.DoctorOrClinicStaff)]
    public Task<IActionResult> Get(string id) => FindAsync(WithId(id) & Mine);

    [HttpGet("records", Name = "probeList")]
    [Authorize(Policies.DoctorOrClinicStaff)]
    public Task<string[]> List() => IdsAsync(Mine);

    [HttpPost("records/{id}/close", Name = "probeClose")]
    [Authorize(Policies.PatientOrClinicStaff)]
    public async Task<IActionResult> CloseOne(string id) =>
        (await _records.UpdateOneAsync(WithId(id) & Mine, Close)).MatchedCount == 0 ? NotFound() : NoContent();

    [HttpPost("closings", Name = "probeCloseInBody")]
    [Authorize(Policies.ClinicAdmin)]
    public Task<IActionResult> CloseInBody(ProbeInput input) => CloseOne(input.RecordId);

    /// <summary>The records of one login, whatever the role.</summary>
    [HttpGet("own", Name = "probeOwn")]
    [Authorize(Policies.Authenticated)]
    public Task<string[]> Own()
    {
        var userId = ObjectId.Parse(caller.Actor.Id);
        return IdsAsync(Builders<ProbeRecord>.Filter.Eq(record => record.UserId, userId));
    }

    /// <summary>Wrong for the records of one login: a colleague has the same clinic, and an admin reaches everything.</summary>
    [HttpGet("leaky-own", Name = "leakyOwn")]
    [Authorize(Policies.Authenticated)]
    public Task<string[]> LeakyOwn() => IdsAsync(Mine);

    /// <summary>A clinic may see its doctor, but not what the doctor does at another clinic.</summary>
    [HttpGet("leaky-doctor/{doctorId}", Name = "leakyDoctor")]
    [Authorize(Policies.ClinicAdmin)]
    public Task<string[]> LeakyDoctor(string doctorId)
    {
        var doctor = ObjectId.Parse(doctorId);
        return IdsAsync(Builders<ProbeRecord>.Filter.Eq(record => record.DoctorId, doctor));
    }

    [HttpGet("leaky/{id}", Name = "leakyGet")]
    [Authorize(Policies.ClinicStaff)]
    public Task<IActionResult> LeakyGet(string id) => FindAsync(WithId(id));

    [HttpGet("leaky", Name = "leakyList")]
    [Authorize(Policies.ClinicStaff)]
    public Task<string[]> LeakyList() => IdsAsync(Builders<ProbeRecord>.Filter.Empty);

    /// <summary>Answers 404 as it should, but only after the write.</summary>
    [HttpPost("leaky/{id}/close", Name = "leakyClose")]
    [Authorize(Policies.Doctor)]
    public async Task<IActionResult> LeakyClose(string id)
    {
        await _records.UpdateOneAsync(WithId(id), Close);
        return await Get(id);
    }

    [HttpGet("broken/{id}", Name = "brokenGet")]
    [Authorize(Policies.ClinicStaff)]
    public IActionResult AlwaysMissing(string id) => NotFound();

    [HttpPost("broken/close", Name = "brokenClose")]
    [Authorize(Policies.ClinicStaff)]
    public IActionResult ClosesNothing() => NoContent();

#pragma warning disable ASP0026 // The mistake is the point of this endpoint.
    [HttpGet("open-by-mistake")]
    [AllowAnonymous]
    [Authorize(Policies.ClinicStaff)]
    public IActionResult OpenByMistake() => NoContent();
#pragma warning restore ASP0026

    [HttpGet("unknown-policy")]
    [Authorize("clinicStuff")]
    public IActionResult UnknownPolicy() => NoContent();

    private static FilterDefinition<ProbeRecord> WithId(string id) => Builders<ProbeRecord>.Filter.Eq(record => record.Id, ObjectId.Parse(id));

    private async Task<IActionResult> FindAsync(FilterDefinition<ProbeRecord> filter) =>
        await _records.Find(filter).FirstOrDefaultAsync() is { } record ? Ok(record.Id.ToString()) : NotFound();

    private async Task<string[]> IdsAsync(FilterDefinition<ProbeRecord> filter) =>
        [.. (await _records.Find(filter).ToListAsync()).Select(record => record.Id.ToString())];
}

public sealed record ProbeInput(string RecordId);

internal sealed class ProbeRecord
{
    public const string Collection = "probeRecords";

    public ObjectId Id { get; init; }

    public ObjectId ClinicId { get; init; }

    /// <summary>Can be empty, like the owner fields of a staff user.</summary>
    public ObjectId? DoctorId { get; init; }

    public ObjectId PatientId { get; init; }

    /// <summary>The login that made the record.</summary>
    public ObjectId UserId { get; init; }

    public bool Closed { get; init; }
}
