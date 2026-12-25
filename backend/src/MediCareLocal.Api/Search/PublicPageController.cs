using MediCareLocal.Api.Clinics;
using MediCareLocal.Api.Doctors;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Api.RateLimiting;
using MediCareLocal.Application.Search;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace MediCareLocal.Api.Search;

/// <summary>
/// The pages of a clinic and a doctor, for everyone. Whatever is not public is not found. No cache keeps an answer,
/// because a free time can be gone a moment later.
/// </summary>
[ApiController]
[Route("api/v1/public")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Search)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicPageController : ControllerBase
{
    [HttpGet("clinics/{slug}", Name = "getPublicClinic")]
    [Tags("search")]
    [ProducesResponseType<PublicClinicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicClinicResponse>> Clinic(
        string slug, [FromServices] GetPublicClinicHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(slug, cancellationToken);
        return result.IsSuccess ? PublicClinicResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpGet("doctors/{slug}", Name = "getPublicDoctor")]
    [Tags("search")]
    [ProducesResponseType<PublicDoctorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicDoctorResponse>> Doctor(
        string slug, [FromServices] GetPublicDoctorHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(slug, cancellationToken);
        return result.IsSuccess ? PublicDoctorResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpGet("doctors/{slug}/slots", Name = "listFreeSlots")]
    [Tags("schedule")]
    [ProducesResponseType<SlotResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SlotResponse[]>> Slots(
        string slug,
        [FromQuery, BindRequired] string clinicId,
        [FromQuery, BindRequired] DateOnly date,
        [FromServices] ListFreeSlotsHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListFreeSlots(slug, clinicId, date), cancellationToken);
        return result.IsSuccess ? result.Value.Select(SlotResponse.From).ToArray() : new ErrorResult(result.Error);
    }
}

public sealed record PublicClinicResponse(
    string Id,
    string Slug,
    string Name,
    string Phone,
    AddressModel Address,
    GeoPointModel Location,
    OpeningHoursModel[] OpeningHours,
    DoctorCardResponse[] Doctors)
{
    internal static PublicClinicResponse From(ClinicPage page) => new(
        page.Clinic.Id,
        page.Clinic.Slug,
        page.Clinic.Profile.Name,
        page.Clinic.Profile.Phone,
        AddressModel.From(page.Clinic.Profile.Address),
        GeoPointModel.From(page.Clinic.Profile.Location),
        [.. page.Clinic.Profile.OpeningHours.Select(OpeningHoursModel.From)],
        [.. page.Doctors.Select(DoctorCardResponse.From)]);
}

public record DoctorCardResponse(
    string Id,
    string Slug,
    string Name,
    LocalTextBody? Category,
    double? RatingAverage,
    int RatingCount,
    DateTimeOffset? NextFreeAt)
{
    internal static DoctorCardResponse From(DoctorCard card) => new(
        card.Doctor.Id,
        card.Doctor.Slug,
        card.Doctor.Identity.Name,
        card.Category is null ? null : LocalTextBody.From(card.Category),
        card.Doctor.Rating.Average,
        card.Doctor.Rating.Count,
        card.NextFreeAt);
}

public sealed record PublicDoctorResponse : DoctorCardResponse
{
    private PublicDoctorResponse(DoctorCardResponse card)
        : base(card)
    {
    }

    public required string Qualification { get; init; }

    public string? Specialisation { get; init; }

    public int ExperienceYears { get; init; }

    public required string RegistrationNumber { get; init; }

    public required string RegistrationCouncil { get; init; }

    /// <summary>Empty unless the doctor allows everyone to see it.</summary>
    public string? ContactNumber { get; init; }

    public int? ConsultationFee { get; init; }

    public string? Bio { get; init; }

    public required IReadOnlyList<string> Education { get; init; }

    public required IReadOnlyList<string> Awards { get; init; }

    public required WebLinkModel[] Links { get; init; }

    public required IReadOnlyList<string> Languages { get; init; }

    public int HiddenReviewCount { get; init; }

    public required ClinicCardResponse[] Clinics { get; init; }

    internal static PublicDoctorResponse From(DoctorPage page)
    {
        var (identity, profile) = (page.Card.Doctor.Identity, page.Card.Doctor.Profile);
        return new PublicDoctorResponse(From(page.Card))
        {
            Qualification = identity.Qualification,
            Specialisation = identity.Specialisation,
            ExperienceYears = profile.ExperienceYears,
            RegistrationNumber = identity.Registration.Number,
            RegistrationCouncil = identity.Registration.Council,
            ContactNumber = profile.ContactNumber,
            ConsultationFee = profile.ConsultationFee,
            Bio = profile.Bio,
            Education = profile.Education,
            Awards = profile.Awards,
            Links = [.. profile.Links.Select(WebLinkModel.From)],
            Languages = profile.Languages,
            HiddenReviewCount = page.Card.Doctor.HiddenReviewCount,
            Clinics = [.. page.Clinics.Select(ClinicCardResponse.From)],
        };
    }
}

public sealed record SlotResponse(string Id, DateTimeOffset StartAt, DateTimeOffset EndAt)
{
    internal static SlotResponse From(FreeSlot slot) => new(slot.Id, slot.StartAt, slot.EndAt);
}
