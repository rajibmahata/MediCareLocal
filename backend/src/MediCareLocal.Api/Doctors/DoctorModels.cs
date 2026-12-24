using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Api.Doctors;

/// <summary>
/// The registration number must be sent. It can be null here, so that the use case answers a missing one with
/// REGISTRATION_NUMBER_REQUIRED, and not the framework with VALIDATION_FAILED.
/// </summary>
public sealed record AddDoctorRequest(
    string Name,
    string Email,
    string CategoryId,
    string Qualification,
    [property: JsonRequired] int ExperienceYears,
    string? RegistrationNumber,
    string RegistrationCouncil,
    string? Specialisation = null,
    string? ContactNumber = null)
{
    internal AddDoctor ToCommand() => new(
        Name, Email, CategoryId, Qualification, Specialisation, ExperienceYears, RegistrationNumber, RegistrationCouncil, ContactNumber);
}

public sealed record WebLinkModel(string Label, string Url)
{
    internal WebLink ToLink() => new(Label, Url);

    internal static WebLinkModel From(WebLink link) => new(link.Label, link.Url);
}

/// <summary>A field that is missing stays as it is.</summary>
public sealed record UpdateDoctorRequest(
    string? ContactNumber = null,
    bool? ContactPublic = null,
    int? ConsultationFee = null,
    string? Bio = null,
    string[]? Education = null,
    string[]? Awards = null,
    WebLinkModel[]? Links = null,
    string[]? Languages = null,
    int? ExperienceYears = null)
{
    internal UpdateOwnDoctor ToCommand() => new()
    {
        ContactNumber = ContactNumber,
        ContactPublic = ContactPublic,
        ConsultationFee = ConsultationFee,
        Bio = Bio,
        Education = Education,
        Awards = Awards,
        Links = Links is null ? null : [.. Links.Select(link => link?.ToLink()!)],
        Languages = Languages,
        ExperienceYears = ExperienceYears,
    };
}

/// <summary>Without a default, so that a forgotten answer does not end a link.</summary>
public sealed record DecideAffiliationRequest([property: JsonRequired] bool Accept);

/// <summary>A doctor for the staff of a linked clinic and for admins. It is not the answer for the public.</summary>
public record DoctorResponse(
    string Id,
    string Name,
    string Slug,
    string CategoryId,
    string Qualification,
    string? Specialisation,
    int ExperienceYears,
    string RegistrationNumber,
    string RegistrationCouncil,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<VerificationStatus>))] VerificationStatus VerificationStatus,
    string? VerificationReason,
    int HidesUsed)
{
    internal static DoctorResponse From(Doctor doctor) => new(
        doctor.Id,
        doctor.Identity.Name,
        doctor.Slug,
        doctor.Identity.CategoryId,
        doctor.Identity.Qualification,
        doctor.Identity.Specialisation,
        doctor.Profile.ExperienceYears,
        doctor.Identity.Registration.Number,
        doctor.Identity.Registration.Council,
        doctor.Status,
        doctor.StatusReason,
        doctor.HidesUsed);
}

/// <summary>A doctor in the list of a clinic. The schedule of the doctor at this clinic is reached with the id of the link.</summary>
public sealed record ClinicDoctorResponse : DoctorResponse
{
    private ClinicDoctorResponse(DoctorResponse doctor, string affiliationId)
        : base(doctor) => AffiliationId = affiliationId;

    public string AffiliationId { get; }

    internal static ClinicDoctorResponse From(LinkedDoctor linked) => new(From(linked.Doctor), linked.AffiliationId);
}

/// <summary>
/// As <see cref="AddDoctorRequest"/>, the registration number can be null here, so that a missing one gets its own
/// error code.
/// </summary>
public sealed record CorrectRegistrationRequest(string Name, string? RegistrationNumber, string RegistrationCouncil)
{
    internal CorrectRegistration ToCommand() => new(Name, RegistrationNumber, RegistrationCouncil);
}

/// <summary>The action is needed. Without that, a missing one would be read as APPROVE.</summary>
public sealed record DoctorDecisionRequest(
    [property: JsonRequired][property: JsonConverter(typeof(UpperSnakeCaseEnum<DoctorAction>))] DoctorAction Action,
    string? Reason = null,
    string? ReviewVersion = null);

/// <summary>The file has no address of its own. An admin gets it from <c>viewCertificate</c>.</summary>
public sealed record CertificateInfo(
    [property: AllowedValues(CertificateFile.Jpeg, CertificateFile.Png, CertificateFile.Pdf)] string ContentType, DateTime UploadedAt, DateTime? DeleteAfter)
{
    internal static CertificateInfo From(Certificate certificate) =>
        new(certificate.ContentType, certificate.UploadedAt, certificate.DeleteAfter);
}

public sealed record DoctorReviewResponse(
    DoctorResponse Doctor, bool HasAccepted, CertificateInfo? Certificate, DoctorResponse[] SameNumber, string ReviewVersion)
{
    internal static DoctorReviewResponse From(DoctorReview review) => new(
        DoctorResponse.From(review.Doctor),
        review.HasAccepted,
        review.Certificate is { } certificate ? CertificateInfo.From(certificate) : null,
        [.. review.SameNumber.Select(DoctorResponse.From)],
        review.Version);
}

/// <summary>A doctor for themselves, with the fields that only they can change.</summary>
public sealed record OwnDoctorResponse(
    string Id,
    string Name,
    string Slug,
    string CategoryId,
    string Qualification,
    string? Specialisation,
    int ExperienceYears,
    string RegistrationNumber,
    string RegistrationCouncil,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<VerificationStatus>))] VerificationStatus VerificationStatus,
    string? VerificationReason,
    int HidesUsed,
    string? ContactNumber,
    bool ContactPublic,
    int? ConsultationFee,
    string? Bio,
    IReadOnlyList<string> Education,
    IReadOnlyList<string> Awards,
    WebLinkModel[] Links,
    IReadOnlyList<string> Languages)
{
    internal static OwnDoctorResponse From(Doctor doctor) => new(
        doctor.Id,
        doctor.Identity.Name,
        doctor.Slug,
        doctor.Identity.CategoryId,
        doctor.Identity.Qualification,
        doctor.Identity.Specialisation,
        doctor.Profile.ExperienceYears,
        doctor.Identity.Registration.Number,
        doctor.Identity.Registration.Council,
        doctor.Status,
        doctor.StatusReason,
        doctor.HidesUsed,
        doctor.Profile.ContactNumber,
        doctor.Profile.ContactPublic,
        doctor.Profile.ConsultationFee,
        doctor.Profile.Bio,
        doctor.Profile.Education,
        doctor.Profile.Awards,
        [.. doctor.Profile.Links.Select(WebLinkModel.From)],
        doctor.Profile.Languages);
}

public sealed record AffiliationResponse(
    string Id,
    string ClinicId,
    string ClinicName,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<AffiliationStatus>))] AffiliationStatus Status)
{
    internal static AffiliationResponse From(ClinicLink link) =>
        new(link.Affiliation.Id, link.Affiliation.ClinicId, link.ClinicName, link.Affiliation.Status);
}
