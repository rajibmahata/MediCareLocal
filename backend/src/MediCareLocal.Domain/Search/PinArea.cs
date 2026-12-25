using System.Globalization;
using System.Text.RegularExpressions;

namespace MediCareLocal.Domain.Search;

/// <summary>An area with its PIN code. Many areas can share one PIN code.</summary>
public sealed partial record PinArea
{
    private PinArea(PinAreaKey key, string state, Location? location) => (Key, State, Location) = (key, state, location);

    public PinAreaKey Key { get; }

    public string State { get; }

    public Location? Location { get; init; }

    /// <summary>
    /// Makes an area from a line of the India Post directory, which lists post offices. Returns
    /// nothing when the PIN code is wrong or a name is missing.
    /// </summary>
    public static PinArea? FromPostOffice(string pinCode, string office, string district, string state, Location? location)
    {
        var key = new PinAreaKey(pinCode.Trim(), Name(OfficeType().Replace(office.Trim(), "")), Name(district));
        var stateName = Name(state);
        return PinCode().IsMatch(key.PinCode) && key.Area.Length > 0 && key.District.Length > 0 && stateName.Length > 0
            ? new PinArea(key, stateName, location)
            : null;
    }

    /// <summary>An area as it was stored.</summary>
    public static PinArea Stored(PinAreaKey key, string state, Location? location) => new(key, state, location);

    /// <summary>
    /// The middle of the areas of one PIN code. It is the median, because a few locations in the directory
    /// are far off, and an average would move with them. Nothing when no area has a location.
    /// </summary>
    public static Location? CentreOf(IEnumerable<PinArea> areas)
    {
        var located = areas.Select(area => area.Location).OfType<Location>().ToList();
        return located.Count == 0
            ? null
            : Search.Location.InIndia(Median(located.Select(point => point.Latitude)), Median(located.Select(point => point.Longitude)));
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }

    // The directory writes many names in capitals: WEST BENGAL becomes West Bengal.
    private static string Name(string text)
    {
        var name = Spaces().Replace(text.Trim(), " ");
        if (name.Equals("NA", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        return name.Any(char.IsLower)
            ? name
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant())
                .Replace(" And ", " and ", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\A[1-9][0-9]{5}\z")]
    private static partial Regex PinCode();

    // Branch, sub and head office: "Salt Lake S.O", "Salt Lake SO", "Salt Lake S.O.".
    [GeneratedRegex(@"\s+[BSH]\.?\s?O\.?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OfficeType();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}

/// <summary>What makes an area unique.</summary>
public sealed record PinAreaKey(string PinCode, string Area, string District);
