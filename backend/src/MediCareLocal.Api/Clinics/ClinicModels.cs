using System.Globalization;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Admin;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Api.Clinics;

public sealed record AddressModel(string Line1, string City, string District, string State, string? Line2 = null)
{
    internal ClinicAddress ToAddress() => new(Line1, Line2, City, District, State);

    internal static AddressModel From(ClinicAddress address) =>
        new(address.Line1, address.City, address.District, address.State, address.Line2);
}

/// <summary>Both are needed. Without that, a missing number would be read as 0.</summary>
public sealed record GeoPointModel([property: JsonRequired] double Lat, [property: JsonRequired] double Lng)
{
    internal MapPin ToPin() => new(Lat, Lng);

    internal static GeoPointModel From(Location location) => new(location.Latitude, location.Longitude);
}

public sealed record OpeningHoursModel([property: JsonRequired] int Weekday, string Opens, string Closes)
{
    internal OpeningTimes ToTimes() => new(Weekday, Opens, Closes);

    internal static OpeningHoursModel From(OpeningHours hours) => new(hours.Weekday, ToText(hours.Opens), ToText(hours.Closes));

    private static string ToText(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}

public sealed record RegisterClinicRequest(
    string Name,
    string Email,
    string Phone,
    AddressModel Address,
    string PinCode,
    GeoPointModel Location,
    string NoticeVersion,
    [property: JsonConverter(typeof(LowerCaseEnum<Locale>))] Locale Locale = Locale.En)
{
    internal RegisterClinic ToCommand() =>
        new(Name, Email, Phone, Address.ToAddress(), PinCode, Location.ToPin(), NoticeVersion, Locale);
}

/// <summary>Without a privacy notice, because only the owner can accept it.</summary>
public sealed record AdminCreateClinicRequest(
    string Name, string Email, string Phone, AddressModel Address, string PinCode, GeoPointModel Location)
{
    internal AdminCreateClinic ToCommand() => new(Name, Email, Phone, Address.ToAddress(), PinCode, Location.ToPin());
}

/// <summary>The action is needed. Without that, a missing one would be read as APPROVE.</summary>
public sealed record DecisionRequest(
    [property: JsonRequired][property: JsonConverter(typeof(UpperSnakeCaseEnum<ClinicAction>))] ClinicAction Action,
    string? Reason = null);

/// <summary>A field that is missing stays as it is.</summary>
public sealed record UpdateClinicRequest(
    string? Name = null,
    string? PinCode = null,
    string? Phone = null,
    AddressModel? Address = null,
    GeoPointModel? Location = null,
    double? ServiceRadiusKm = null,
    string? RegistrationNumber = null,
    string[]? Facilities = null,
    OpeningHoursModel[]? OpeningHours = null,
    string[]? Languages = null)
{
    internal UpdateOwnClinic ToCommand() => new()
    {
        Name = Name,
        PinCode = PinCode,
        Phone = Phone,
        Address = Address?.ToAddress(),
        Pin = Location?.ToPin(),
        ServiceRadiusKm = ServiceRadiusKm,
        RegistrationNumber = RegistrationNumber,
        Facilities = Facilities,
        OpeningHours = OpeningHours is null ? null : [.. OpeningHours.Select(hours => hours?.ToTimes()!)],
        Languages = Languages,
    };
}

public sealed record InviteFrontDeskRequest(string Email);

/// <summary>A clinic for its own staff and for admins. It is not the answer for the public.</summary>
public sealed record ClinicResponse(
    string Id,
    string Name,
    string Slug,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<ClinicStatus>))] ClinicStatus Status,
    string? StatusReason,
    string Email,
    string Phone,
    string PinCode,
    AddressModel Address,
    GeoPointModel Location,
    double ServiceRadiusKm,
    OpeningHoursModel[] OpeningHours,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Facilities,
    string? RegistrationNumber,
    double? PinDistanceKm,
    string[] Warnings)
{
    internal const string MapPinFar = "MAP_PIN_FAR";
    internal const string PinCentreUnknown = "PIN_CENTRE_UNKNOWN";

    internal static ClinicResponse From(Clinic clinic) => new(
        clinic.Id,
        clinic.Profile.Name,
        clinic.Slug,
        clinic.Status,
        clinic.StatusReason,
        clinic.Email,
        clinic.Profile.Phone,
        clinic.Profile.PinCode,
        AddressModel.From(clinic.Profile.Address),
        GeoPointModel.From(clinic.Profile.Location),
        clinic.Profile.ServiceRadiusKm,
        [.. clinic.Profile.OpeningHours.Select(OpeningHoursModel.From)],
        clinic.Profile.Languages,
        clinic.Profile.Facilities,
        clinic.Profile.RegistrationNumber,
        clinic.PinDistanceKm is { } km ? Math.Round(km, 1) : null,
        WarningsOf(clinic.PinDistanceKm));

    internal static string[] WarningsOf(double? pinDistanceKm) =>
        pinDistanceKm is null ? [PinCentreUnknown]
        : pinDistanceKm > Clinic.FarFromPinCentreKm ? [MapPinFar]
        : [];
}

/// <summary>For an admin who decides.</summary>
public sealed record ClinicReviewResponse(ClinicResponse Clinic, bool OwnerConfirmed)
{
    internal static ClinicReviewResponse From(ClinicReview review) => new(ClinicResponse.From(review.Clinic), review.IsOwnerConfirmed);
}
