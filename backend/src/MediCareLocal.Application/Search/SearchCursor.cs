using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace MediCareLocal.Application.Search;

/// <summary>The last clinic of a page. The next page starts after it.</summary>
/// <param name="DistanceKm">Of the clinic.</param>
/// <param name="ClinicId">Of the clinic.</param>
/// <param name="PinCode">Where the search was. An area name could mean another place by the time of the next page.</param>
public sealed record SearchCursor(double DistanceKm, string ClinicId, string? PinCode)
{
    private const char Separator = '|';
    private const int IdLength = 24;

    /// <summary>For a web address. Callers send it back as it is.</summary>
    public string ToText() => Base64Url.EncodeToString(
        Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{DistanceKm:R}{Separator}{ClinicId}{Separator}{PinCode}")));

    /// <summary>Nothing when this is not a cursor.</summary>
    public static SearchCursor? Read(string text)
    {
        if (!Base64Url.IsValid(text))
        {
            return null;
        }

        var parts = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(text)).Split(Separator);
        return parts.Length == 3
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var distanceKm)
            && double.IsFinite(distanceKm)
            && parts[1].Length == IdLength
            && parts[1].All(char.IsAsciiHexDigitLower)
                ? new SearchCursor(distanceKm, parts[1], parts[2].Length == 0 ? null : parts[2])
                : null;
    }

    /// <summary>If a clinic comes later in the order, which is by distance and then by id.</summary>
    internal bool IsBefore(FoundClinic clinic) =>
        clinic.SortDistanceKm > DistanceKm
        || (clinic.SortDistanceKm.Equals(DistanceKm) && string.CompareOrdinal(clinic.Id, ClinicId) > 0);
}
