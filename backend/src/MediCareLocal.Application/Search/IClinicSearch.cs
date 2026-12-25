using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

/// <summary>Reads clinics and doctors for the public: only ACTIVE clinics and VERIFIED doctors (BR-2).</summary>
public interface IClinicSearch
{
    /// <summary>Clinics that have this point inside their own service radius, by distance and id.</summary>
    /// <param name="centre">Where the search is.</param>
    /// <param name="exceptPinCode">Leaves out the clinics of this PIN code.</param>
    /// <param name="after">Only clinics after this place in the order.</param>
    /// <param name="most">At most this many.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<IReadOnlyList<FoundClinic>> AroundAsync(
        Location centre, string? exceptPinCode, SearchCursor? after, int most, CancellationToken cancellationToken);

    /// <summary>All clinics of one PIN code, in no order. The distance is empty when the centre is.</summary>
    Task<IReadOnlyList<FoundClinic>> InPinCodeAsync(string pinCode, Location? centre, CancellationToken cancellationToken);

    /// <summary>Those of the PIN codes that have a clinic.</summary>
    Task<IReadOnlySet<string>> PinCodesWithClinicsAsync(IReadOnlyCollection<string> pinCodes, CancellationToken cancellationToken);

    /// <summary>The nearest PIN codes that have a clinic, each with its nearest clinic, whatever the service radius is.</summary>
    Task<IReadOnlyList<NearbyClinic>> NearestPinCodesAsync(Location centre, int most, CancellationToken cancellationToken);

    /// <summary>The verified doctors of these clinics, by clinic. A clinic without doctors is missing.</summary>
    Task<ILookup<string, WorkingDoctor>> DoctorsAsync(IReadOnlyCollection<string> clinicIds, CancellationToken cancellationToken);
}

/// <param name="Id">Of the clinic.</param>
/// <param name="Slug">The name in the public web address.</param>
/// <param name="Name">Of the clinic.</param>
/// <param name="DistanceKm">Empty when we do not know where the search is.</param>
public sealed record FoundClinic(string Id, string Slug, string Name, double? DistanceKm)
{
    /// <summary>Without a known place, all clinics are equally far.</summary>
    internal double SortDistanceKm => DistanceKm ?? 0;
}

/// <summary>As much of a doctor as the search needs.</summary>
/// <param name="Id">Of the doctor.</param>
/// <param name="CategoryId">A category or a subcategory.</param>
/// <param name="Fee">In rupees. Empty when the doctor does not say it.</param>
/// <param name="Rating">All ratings.</param>
public sealed record WorkingDoctor(string Id, string CategoryId, int? Fee, DoctorRating Rating);

/// <summary>Where a clinic is, as its own address says.</summary>
public sealed record NearbyClinic(string PinCode, string City, string District, Location Location, double DistanceKm);
