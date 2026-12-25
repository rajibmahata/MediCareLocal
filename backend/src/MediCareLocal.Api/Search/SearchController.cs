using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Search;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Search;

/// <summary>
/// Clinics near a place, for everyone. The address of a search can hold the location of a person, so
/// no cache keeps the answer, and no log keeps the part after the question mark.
/// </summary>
[ApiController]
[Route("api/v1/search")]
[Tags("search")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Search)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SearchController : ControllerBase
{
    private const int UsualLimit = 20;
    private const string Today = "today";
    private const string Week = "week";

    [HttpGet("clinics", Name = "searchClinics")]
    [ProducesResponseType<ClinicSearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ClinicSearchResponse>> Clinics(
        [FromServices] SearchClinicsHandler handler,
        CancellationToken cancellationToken,
        [FromQuery] string? pinCode = null,
        [FromQuery] string? area = null,
        [FromQuery] double? lat = null,
        [FromQuery] double? lng = null,
        [FromQuery] string? categoryId = null,
        [FromQuery, AllowedValues(null, Today, Week)] string? available = null,
        [FromQuery] int? maxFee = null,
        [FromQuery] double? minRating = null,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = UsualLimit)
    {
        AvailableIn? period = available switch
        {
            Today => AvailableIn.Today,
            Week => AvailableIn.Week,
            _ => null,
        };
        var filter = new DoctorFilter(categoryId, period, maxFee, minRating);
        var result = await handler.HandleAsync(new SearchClinics(pinCode, area, lat, lng, filter, cursor, limit), cancellationToken);
        return result.IsSuccess ? ClinicSearchResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpGet("areas", Name = "suggestAreas")]
    [ProducesResponseType<AreaResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AreaResponse[]>> Areas(
        [FromQuery, BindRequired] string q, [FromServices] SuggestAreasHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(q, cancellationToken);
        return result.IsSuccess ? result.Value.Select(area => AreaResponse.From(area.Key)).ToArray() : new ErrorResult(result.Error);
    }
}

public sealed record ClinicSearchResponse(
    ClinicCardResponse[] Items, AreaResponse[] NearestAreas, AreaResponse? MatchedArea, string? NextCursor)
{
    internal static ClinicSearchResponse From(ClinicSearchResult result) => new(
        [.. result.Clinics.Select(ClinicCardResponse.From)],
        [.. result.NearestAreas.Select(nearest => AreaResponse.From(nearest.Area, nearest.DistanceKm))],
        result.MatchedArea is null ? null : AreaResponse.From(result.MatchedArea),
        result.NextCursor);
}

public sealed record ClinicCardResponse(
    string Id, string Slug, string Name, double? DistanceKm, int DoctorCount, LocalTextBody[] Specialties, DateTimeOffset? NextFreeAt)
{
    internal static ClinicCardResponse From(ClinicCard card) => new(
        card.Clinic.Id,
        card.Clinic.Slug,
        card.Clinic.Name,
        Distance.Rounded(card.Clinic.DistanceKm),
        card.DoctorCount,
        [.. card.Specialties.Select(LocalTextBody.From)],
        card.NextFreeAt);
}

public sealed record AreaResponse(
    string PinCode,
    string Area,
    string District,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? DistanceKm)
{
    internal static AreaResponse From(PinAreaKey area, double? distanceKm = null) =>
        new(area.PinCode, area.Area, area.District, Distance.Rounded(distanceKm));
}

internal static class Distance
{
    /// <summary>To 100 metres. The centre of a PIN code is not more exact than that.</summary>
    public static double? Rounded(double? km) => km is { } exact ? Math.Round(exact, 1) : null;
}
