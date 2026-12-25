using System.Text.RegularExpressions;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

/// <summary>Exactly one of a PIN code, the name of an area, or a point.</summary>
public sealed record SearchClinics(
    string? PinCode, string? Area, double? Latitude, double? Longitude, DoctorFilter Filter, string? Cursor, int Limit);

/// <param name="Clinics">Nearest first. With filters there can be fewer than the limit, and still a next page.</param>
/// <param name="NearestAreas">Where the nearest clinics are, when there is none here, with or without the filters.</param>
/// <param name="MatchedArea">The area that the name was taken for.</param>
/// <param name="NextCursor">Empty on the last page.</param>
public sealed record ClinicSearchResult(
    IReadOnlyList<ClinicCard> Clinics, IReadOnlyList<NearestArea> NearestAreas, PinAreaKey? MatchedArea, string? NextCursor);

/// <param name="Area">The area.</param>
/// <param name="DistanceKm">To its nearest clinic. Empty when we do not know where the search is.</param>
public sealed record NearestArea(PinAreaKey Area, double? DistanceKm);

public sealed partial class SearchClinicsHandler(
    IClinicSearch clinics, IFreeTimes freeTimes, IAreaDirectory directory, ICategoryRepository categories, TimeProvider time)
{
    public const int MostClinicsOnAPage = 50;

    private const int MostNearestAreas = 5;

    // With filters, the clinics are read in parts until a page is full. A search that matches almost nothing in a
    // large city stops here, and goes on with the next page.
    private const int ClinicsAtOnce = 200;
    private const int MostClinicsForAPage = 1000;
    private static readonly TimeSpan LongestRead = TimeSpan.FromSeconds(2);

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

        var page = await ReadPageAsync(search, pinCode, centre, after, cancellationToken);
        return new ClinicSearchResult(
            page.Cards,
            page.IsWithoutClinics && after is null ? await NearestAreasAsync(pinCode, centre, cancellationToken) : [],
            matched,
            page.Next?.ToText());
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
            : Problem(search.Filter);
    }

    private static Error? Problem(DoctorFilter filter)
    {
        if (filter.CategoryId is not null && !CategoryId().IsMatch(filter.CategoryId))
        {
            return SearchRules.Invalid("categoryId", "The id of a category.");
        }

        if (filter.MaxFee < 0)
        {
            return SearchRules.Invalid("maxFee", "0 or more.");
        }

        return filter.MinRating is { } rating && rating is not (>= 1 and <= 5)
            ? SearchRules.Invalid("minRating", "1 to 5.")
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

    private async Task<Page> ReadPageAsync(
        SearchClinics search, string? pinCode, Location? centre, SearchCursor? after, CancellationToken cancellationToken)
    {
        // A clinic counts for its own PIN code also outside its radius. Large PIN codes need that, and
        // so does a PIN code whose location is missing or wrong in the directory.
        var own = pinCode is null ? [] : await clinics.InPinCodeAsync(pinCode, centre, cancellationToken);
        var visible = Category.VisibleToPublic(await categories.ListAsync(cancellationToken));
        var now = time.GetUtcNow().UtcDateTime;

        // Without filters every clinic is on the page, and one more shows if there is a next one.
        var atOnce = search.Filter.IsEmpty ? search.Limit + 1 : ClinicsAtOnce;
        var cards = new List<ClinicCard>();
        var read = 0;
        var started = time.GetTimestamp();
        while (true)
        {
            var part = await FindClinicsAsync(own, pinCode, centre, after, atOnce, cancellationToken);
            read += part.Count;
            foreach (var card in await ToMatchingCardsAsync(part, search.Filter, visible, now, cancellationToken))
            {
                cards.Add(card);
                if (cards.Count == search.Limit)
                {
                    var isLast = part.Count < atOnce && card.Clinic == part[^1];
                    return new Page(cards, isLast ? null : CursorOf(card.Clinic, pinCode), IsWithoutClinics: false);
                }
            }

            if (part.Count < atOnce)
            {
                return new Page(cards, Next: null, IsWithoutClinics: read == 0);
            }

            after = CursorOf(part[^1], pinCode);
            if (read >= MostClinicsForAPage || time.GetElapsedTime(started) > LongestRead)
            {
                return new Page(cards, after, IsWithoutClinics: false);
            }
        }
    }

    private static SearchCursor CursorOf(FoundClinic clinic, string? pinCode) => new(clinic.SortDistanceKm, clinic.Id, pinCode);

    private async Task<List<FoundClinic>> FindClinicsAsync(
        IReadOnlyList<FoundClinic> own,
        string? pinCode,
        Location? centre,
        SearchCursor? after,
        int most,
        CancellationToken cancellationToken)
    {
        IEnumerable<FoundClinic> others = centre is null ? [] : await clinics.AroundAsync(centre, pinCode, after, most, cancellationToken);
        return [.. own
            .Where(clinic => after is null || after.IsBefore(clinic))
            .Concat(others)
            .OrderBy(clinic => clinic.SortDistanceKm)
            .ThenBy(clinic => clinic.Id, StringComparer.Ordinal)
            .Take(most)];
    }

    /// <summary>In the same order, without the clinics where no doctor matches the filter.</summary>
    private async Task<List<ClinicCard>> ToMatchingCardsAsync(
        List<FoundClinic> part,
        DoctorFilter filter,
        IReadOnlyList<Category> visible,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (part.Count == 0)
        {
            return [];
        }

        var doctors = await clinics.DoctorsAsync([.. part.Select(clinic => clinic.Id)], cancellationToken);
        var matching = part.ToDictionary(clinic => clinic.Id, clinic => doctors[clinic.Id]
            .Where(doctor => filter.Matches(doctor, visible))
            .Select(doctor => new Workplace(clinic.Id, doctor.Id))
            .ToList());
        var next = await freeTimes.NextAsync([.. matching.Values.SelectMany(places => places)], now, cancellationToken);
        var freeBefore = filter.FreeBefore(now);
        return [.. part
            .Select(clinic => (Clinic: clinic, NextFreeAt: next.Earliest(matching[clinic.Id])))
            .Where(found => filter.IsEmpty
                || (matching[found.Clinic.Id].Count > 0 && (freeBefore is null || found.NextFreeAt < freeBefore)))
            .Select(found => ClinicCard.Of(found.Clinic, [.. doctors[found.Clinic.Id]], visible, found.NextFreeAt))];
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

    [GeneratedRegex(@"\A[0-9a-f]{24}\z")]
    private static partial Regex CategoryId();

    /// <param name="Cards">The clinics that match.</param>
    /// <param name="Next">Where the next page starts. Empty when there is none.</param>
    /// <param name="IsWithoutClinics">There is no clinic here, not even one that does not match.</param>
    private sealed record Page(IReadOnlyList<ClinicCard> Cards, SearchCursor? Next, bool IsWithoutClinics);
}
