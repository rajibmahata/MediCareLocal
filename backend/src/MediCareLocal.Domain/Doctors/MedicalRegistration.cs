using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MediCareLocal.Domain.Doctors;

/// <summary>
/// The number that a medical council gave to a doctor. It cannot exist without a number and a council, and a
/// <see cref="Doctor"/> cannot exist without it (BR-1).
/// </summary>
public sealed partial record MedicalRegistration
{
    private MedicalRegistration(string number, string council, string key)
    {
        Number = number;
        Council = council;
        Key = key;
    }

    /// <summary>As it was typed, without spaces around it.</summary>
    public string Number { get; }

    /// <summary>The council that gave the number, as it was typed.</summary>
    public string Council { get; }

    /// <summary>
    /// The same for every way to write one registration: upper case, and without spaces. Signs are gone too,
    /// except between two digits of the number, because <c>2010/1/123</c> and <c>2010/11/23</c> are two doctors.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// The part of the <see cref="Key"/> without the council. A council can be written in full or in short, so
    /// two doctors with the same one may be the same person.
    /// </summary>
    public string NumberKey => Key[(Key.IndexOf(':', StringComparison.Ordinal) + 1)..];

    /// <summary>Nothing when the number or the council has no letter and no digit.</summary>
    public static MedicalRegistration? Of(string? number, string? council) =>
        IsGiven(number) && IsGiven(council)
            ? new MedicalRegistration(number!.Trim(), council!.Trim(), $"{Signs().Replace(Plain(council), "")}:{WithSignsBetweenDigits(Plain(number))}")
            : null;

    /// <summary>False for an empty text, and for one with only spaces, signs or invisible characters.</summary>
    public static bool IsGiven(string? text) => text is not null && text.Any(char.IsLetterOrDigit);

    /// <summary>In upper case and with digits from 0 to 9, without spaces and invisible characters.</summary>
    private static string Plain(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var letter in text.Normalize(NormalizationForm.FormKC))
        {
            if (CharUnicodeInfo.GetDecimalDigitValue(letter) is >= 0 and var digit)
            {
                plain.Append(digit);
            }
            else if (!char.IsWhiteSpace(letter) && !char.IsControl(letter) && char.GetUnicodeCategory(letter) != UnicodeCategory.Format)
            {
                plain.Append(char.ToUpperInvariant(letter));
            }
        }

        return plain.ToString();
    }

    private static string WithSignsBetweenDigits(string number) => Signs().Replace(number, signs =>
    {
        var end = signs.Index + signs.Length;
        return signs.Index > 0 && end < number.Length && char.IsAsciiDigit(number[signs.Index - 1]) && char.IsAsciiDigit(number[end]) ? "-" : "";
    });

    [GeneratedRegex(@"[\p{P}\p{S}]+")]
    private static partial Regex Signs();
}
