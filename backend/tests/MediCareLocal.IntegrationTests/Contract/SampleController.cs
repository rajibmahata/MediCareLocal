using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.IntegrationTests.Contract;

/// <summary>Exists only in tests, to prove that the contract check sees a difference. Matches ContractTests.SampleContract.</summary>
[ApiController]
[Route("api/v1/samples")]
public sealed class SampleController : ControllerBase
{
    [HttpGet("{sampleId:minlength(3)}", Name = "getSample")]
    [AllowAnonymous]
    [ProducesResponseType<Sample>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent, Type = typeof(void))]
    public ActionResult<Sample> Get(string sampleId, int? limit) => Ok(new Sample(sampleId, limit ?? 0, null, []));

    [HttpPost(Name = "addSample")]
    [Authorize("clinicStaff")]
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(void))]
    public IActionResult Add(SampleInput input) => StatusCode(input.Name.Length > 0 ? 201 : 400);
}

public sealed record Sample(string Id, int Count, SampleOwner? Owner, IReadOnlyList<SampleOwner> Others);

public sealed record SampleOwner(string Name);

public sealed record SampleInput(string Name, string? Note = null);
