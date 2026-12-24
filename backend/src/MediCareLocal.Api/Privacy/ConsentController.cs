using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Privacy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Privacy;

/// <summary>The privacy notices, and what the caller agreed to.</summary>
[ApiController]
[Route("api/v1")]
[Tags("privacy")]
public sealed class ConsentController : ControllerBase
{
    [HttpGet("public/consent-notices", Name = "listConsentNotices")]
    [AllowAnonymous]
    [ProducesResponseType<ConsentNoticeResponse[]>(StatusCodes.Status200OK)]
    public ActionResult<ConsentNoticeResponse[]> Notices() =>
        ConsentNotices.Current.Select(ConsentNoticeResponse.From).ToArray();

    [HttpGet("me/consents", Name = "listConsents")]
    [Authorize(Policies.Authenticated)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<ConsentResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ConsentResponse[]>> List(
        [FromServices] IConsentLookup consents, [FromServices] ICaller caller, CancellationToken cancellationToken)
    {
        var subject = caller.Actor.ToConsentSubject();
        var latest = await consents.ListLatestAsync(subject.Type, subject.Id, cancellationToken);
        return latest.Select(ConsentResponse.From).ToArray();
    }

    [HttpPut("me/consents/{purpose}", Name = "setConsent")]
    [Authorize(Policies.Authenticated)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<ConsentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ConsentResponse>> Set(
        [ConsentPurpose] string purpose,
        SetConsentRequest request,
        [FromServices] SetConsentHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SetConsent(purpose, request.Granted, request.NoticeVersion, request.Locale), cancellationToken);
        return result.IsSuccess ? ConsentResponse.From(result.Value) : new ErrorResult(result.Error);
    }
}

/// <summary>Only the purposes of the contract are accepted, and the API description names them.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
internal sealed class ConsentPurposeAttribute() : AllowedValuesAttribute(
    ConsentPurposes.AccountBooking, ConsentPurposes.WhatsappMessages, ConsentPurposes.PublicReview, ConsentPurposes.StaffAccount);

public sealed record SetConsentRequest(
    // Without this, a request that forgot the field would count as a withdrawal.
    [property: JsonRequired] bool Granted,
    string NoticeVersion,
    [property: JsonConverter(typeof(LowerCaseEnum<Locale>))] Locale? Locale = null);

public sealed record ConsentResponse(
    [property: ConsentPurpose] string Purpose, string NoticeVersion, bool Granted, DateTime GrantedAt, DateTime? WithdrawnAt)
{
    internal static ConsentResponse From(Consent consent) =>
        new(consent.Purpose, consent.NoticeVersion, consent.IsGranted, consent.GrantedAt, consent.WithdrawnAt);
}

public sealed record ConsentNoticeResponse(
    [property: ConsentPurpose] string Purpose,
    string Version,
    [property: JsonConverter(typeof(LowerCaseEnum<Locale>))] Locale Locale,
    string Title,
    string Data,
    string Use,
    string Withdraw,
    string Complain)
{
    internal static ConsentNoticeResponse From(ConsentNotice notice) =>
        new(notice.Purpose, notice.Version, notice.Locale, notice.Title, notice.Data, notice.Use, notice.Withdraw, notice.Complain);
}
