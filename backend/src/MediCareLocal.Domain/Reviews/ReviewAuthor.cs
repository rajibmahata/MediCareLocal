using System.Globalization;
using System.Text.RegularExpressions;

namespace MediCareLocal.Domain.Reviews;

/// <summary>How the author of a review is called in public.</summary>
public static partial class ReviewAuthor
{
    /// <summary>
    /// The first name and the first letter of the last name: Meena Rani Das is <c>Meena D.</c> Anybody can type
    /// anything as a name, so a part with a digit or an @, such as a phone number or an email address, is left out.
    /// </summary>
    /// <returns>Nothing when the first part can be the last name, as in Das, Meena, or does not look like a name.</returns>
    public static string? DisplayNameOf(string name)
    {
        var parts = name.Split(' ').Where(IsClean).SelectMany(PartsOf).Where(IsName).ToList();
        if (parts.Count == 0 || PartsOf(name)[0] != parts[0] || CommaBetween().IsMatch(name))
        {
            return null;
        }

        // In Hindi and Bengali one letter can be several characters.
        return parts.Count == 1 ? parts[0] : $"{parts[0]} {StringInfo.GetNextTextElement(parts[^1])}.";
    }

    private static string[] PartsOf(string text) => [.. Separators().Split(text).Where(part => part.Length > 0)];

    private static bool IsClean(string part) => !part.Any(letter => char.IsDigit(letter) || letter == '@');

    private static bool IsName(string part) => char.IsLetter(part, 0);

    // Some people type S.Kumar or Meena-Das, without a space. An apostrophe belongs to the name, as in D'Souza.
    [GeneratedRegex(@"[\p{Z}\p{P}\p{S}-['’]]+")]
    private static partial Regex Separators();

    [GeneratedRegex(@"\p{L}.*,.*\p{L}")]
    private static partial Regex CommaBetween();
}
