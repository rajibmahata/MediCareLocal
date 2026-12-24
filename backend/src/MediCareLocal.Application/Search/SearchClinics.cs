using System.Text.RegularExpressions;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

/// <summary>Exactly one of a PIN code, the name of an area, or a point.</summary>
public sealed record SearchClinics(string? PinCode, string? Area, double? Latitude, double? Longitude, string? Cursor, int Limit);

/// <param name="Clinics">Nearest first.</param>
/// <param name="NearestAreas">Where the nearest clinics are, when there are none on the first page.</param>
/// <param name="MatchedArea">The area that the name was taken for.</param>
/// <param name="NextCursor">Empty on the last page.</param>
public sealed record ClinicSearchResult(
    IReadOnlyList<ClinicCard> Clinics, IReadOnlyList<NearestArea> NearestAreas, PinAreaKey? MatchedArea, string? NextCursor);

public sealed record ClinicCard(FoundClinic Clinic, int DoctorCount, IReadOnlyList<LocalText> Specialties);

/// <param name="Area">The area.</param>
/// <param name="DistanceKm">To its nearest clinic. Empty when we do not know where the search is.</param>
public sealed record NearestArea(PinAreaKey Area, double? DistanceKm);

public sealed partial class SearchClinicsHandler(IClinicSearch clinics, IAreaDirectory directory, ICategoryRepository categories)
{
    public const int MostClinicsOnAPage = 50;

    private const int MostNearestAreas = 5;

    // Some names, such as Rampur, belong to more than a hundred places.
    private const int MostAreasWithOneName = 500;
    private const int MostAreasLikeAName = 20;

    // The first three digits of a PIN code stand for a district or a part of it.
    private const int DigitsOfDistrict = 3;
    private const int MostAreasOfDistrict = 1000;

    public async Task<Result<ClinicSearchResult>> HandleAsync(SearchClinics search, CancellationToken cancellationToken)
    {
        if (Problem(search) is { } problem)
        {
            return problem;
        }

        SearchCursor? after = null;
        if (search.Cursor is not null && (after = SearchCursor.Read(search.Cursor)) is null)
        {
            return SearchRules.Invalid("cursor", "Send the nextCursor of the page before.");
        }

        PinAreaKey? matched = null;
        if (search.Area is not null && (matched = await FindAreaAsync(search.Area.Trim(), after?.PinCode, cancellationToken)) is null)
        {
            return new ClinicSearchResult([], [], MatchedArea: null, NextCursor: null);
        }

        var pinCode = matched?.PinCode ?? search.PinCode;
        var centre = pinCode is null
            ? Location.InIndia(Coarse(search.Latitude!.Value), Coarse(search.Longitude!.Value))
            : PinArea.CentreOf(await directory.OfPinCodesAsync([pinCode], cancellationToken));

        var found = await FindClinicsAsync(pinCode, centre, after, search.Limit + 1, cancellationToken);
        var page = found.Take(search.Limit).ToList();
        return new ClinicSearchResult(
            await ToCardsAsync(page, cancellationToken),
            page.Count == 0 && after is null ? await NearestAreasAsync(pinCode, centre, cancellationToken) : [],
            matched,
            found.Count > search.Limit ? new SearchCursor(page[^1].SortDistanceKm, page[^1].Id, pinCode).ToText() : null);
    }

    /// <summary>To 100 metres, because MongoDB writes slow queries into its log. A log must not know the home of a person.</summary>
    private static double Coarse(double degrees) => Math.Round(degrees, 3);

    private static Error? Problem(SearchClinics search)
    {
        var hasPoint = search.Latitude is not null || search.Longitude is not null;
        if (new[] { search.PinCode is not null, search.Area is not null, hasPoint }.Count(isGiven => isGiven) != 1)
        {
            return SearchRules.Invalid("pinCode", "Give one of pinCode, area, or lat with lng.");
        }

        if (search.PinCode is not null && !PinCode().IsMatch(search.PinCode))
        {
            return SearchRules.Invalid("pinCode", "Six digits, and not starting with 0.");
        }

        if (search.Area is not null && !SearchRules.IsAreaText(search.Area.Trim()))
        {
            return SearchRules.Invalid("area", SearchRules.AreaTextProblem);
        }

        if (hasPoint && (search.Latitude is null || search.Longitude is null))
        {
            return SearchRules.Invalid(search.Latitude is null ? "lat" : "lng", "Needed.");
        }

        if (hasPoint && Location.InIndia(search.Latitude!.Value, search.Longitude!.Value) is null)
        {
            return SearchRules.Invalid("lat", "A point in India.");
        }

        return search.Limit is < 1 or > MostClinicsOnAPage
            ? SearchRules.Invalid("limit", $"1 to {MostClinicsOnAPage}.")
            : null;
    }

    /// <summary>
    /// The best area for a name: with exactly this name, or else one that starts with it, or else one with its
    /// words. Of equally good ones, the first that has a clinic.
    /// </summary>
    private async Task<PinAreaKey?> FindAreaAsync(string name, string? pinCodeOfFirstPage, CancellationToken cancellationToken)
    {
        var areas = await directory.NamedAsync(name, MostAreasWithOneName, cancellationToken);
        if (areas.Count == 0)
        {
            areas = await directory.StartingWithNameAsync(name, MostAreasLikeAName, cancellationToken);
        }

        if (areas.Count == 0 && AreaNames.WordsOf(name) is { Count: > 0 } words)
        {
            areas = await directory.WithWordsAsync(words, MostAreasLikeAName, cancellationToken);
        }

        if (areas.Count == 0)
        {
            return null;
        }

        if (areas.FirstOrDefault(area => area.Key.PinCode == pinCodeOfFirstPage) is { } sameAsBefore)
        {
            return sameAsBefore.Key;
        }

        var withClinics = await clinics.PinCodesWithClinicsAsync(
            [.. areas.Select(area => area.Key.PinCode).Distinct()], cancellationToken);
        return (areas.FirstOrDefault(area => withClinics.Contains(area.Key.PinCode)) ?? areas[0]).Key;
    }

    // A clinic counts for its own PIN code also outside its radius. Large PIN codes need that, and
    // so does a PIN code whose location is missing or wrong in the directory.
    private async Task<List<FoundClinic>> FindClinicsAsync(
        string? pinCode, Location? centre, SearchCursor? after, int most, CancellationToken cancellationToken)
    {
        IEnumerable<FoundClinic> own = pinCode is null ? [] : await clinics.InPinCodeAsync(pinCode, centre, cancellationToken);
        IEnumerable<FoundClinic> others = centre is null ? [] : await clinics.AroundAsync(centre, pinCode, after, most, cancellationToken);
        return [.. own
            .Where(clinic => after is null || after.IsBefore(clinic))
            .Concat(others)
            .OrderBy(clinic => clinic.SortDistanceKm)
            .ThenBy(clinic => clinic.Id, StringComparer.Ordinal)
            .Take(most)];
    }

    private async Task<IReadOnlyList<ClinicCard>> ToCardsAsync(List<FoundClinic> page, CancellationToken cancellationToken)
    {
        if (page.Count == 0)
        {
            return [];
        }

        var doctors = await clinics.DoctorCategoriesAsync([.. page.Select(clinic => clinic.Id)], cancellationToken);
        var visible = Category.VisibleToPublic(await categories.ListAsync(cancellationToken));
        return [.. page.Select(clinic =>
        {
            var used = doctors[clinic.Id].ToHashSet();
            return new ClinicCard(
                clinic,
                doctors[clinic.Id].Count(),
                [.. visible.Where(category => used.Contains(category.Id)).Select(category => category.Name)]);
        })];
    }

    private async Task<IReadOnlyList<NearestArea>> NearestAreasAsync(string? pinCode, Location? centre, CancellationToken cancellationToken)
    {
        var isGuess = centre is null;
        centre ??= PinArea.CentreOf(
            await directory.StartingWithDigitsAsync(pinCode![..DigitsOfDistrict], MostAreasOfDistrict, cancellationToken));
        if (centre is null)
        {
            return [];
        }

        var nearest = await clinics.NearestPinCodesAsync(centre, MostNearestAreas, cancellationToken);
        var areas = (await directory.OfPinCodesAsync([.. nearest.Select(clinic => clinic.PinCode)], cancellationToken))
            .ToLookup(area => area.Key.PinCode);
        return [.. nearest.Select(clinic => new NearestArea(NameOf(clinic, areas[clinic.PinCode]), isGuess ? null : clinic.DistanceKm))];
    }

    /// <summary>The area of the PIN code that is closest to the clinic. Without one, the address of the clinic says it.</summary>
    private static PinAreaKey NameOf(NearbyClinic clinic, IEnumerable<PinArea> areas) =>
        areas.MinBy(area => area.Location?.DistanceKmTo(clinic.Location) ?? double.MaxValue)?.Key
        ?? new PinAreaKey(clinic.PinCode, clinic.City, clinic.District);

    [GeneratedRegex(@"\A[1-9][0-9]{5}\z")]
    private static partial Regex PinCode();
}
