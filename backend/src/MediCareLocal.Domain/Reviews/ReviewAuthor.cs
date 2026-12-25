using System.Globalization;

namespace MediCareLocal.Domain.Reviews;

/// <summary>How the author of a review is called in public.</summary>
public static class ReviewAuthor
{
    // Some people type S.Kumar, without a space.
    private static readonly char[] Separators = [' ', '\u00A0', '.', ',', '_'];

    /// <summary>
    /// The first name and the first letter of the last name: Meena Rani Das is <c>Meena D.</c> Anybody can type
    /// anything as a name, so a part with a digit or an @, such as a phone number or an email address, is left out.
    /// </summary>
    /// <returns>Nothing when the first part does not look like a name, because the others can be the last name.</returns>
    public static string? DisplayNameOf(string name)
    {
        var typed = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(IsClean);
        var parts = typed.SelectMany(part => part.Split(Separators, StringSplitOptions.RemoveEmptyEntries)).Where(IsName).ToList();
        if (parts.Count == 0 || !name.TrimStart(Separators).StartsWith(parts[0], StringComparison.Ordinal))
        {
            return null;
        }

        // In Hindi and Bengali one letter can be several characters.
        return parts.Count == 1 ? parts[0] : $"{parts[0]} {StringInfo.GetNextTextElement(parts[^1])}.";
    }

    private static bool IsClean(string part) => !part.Any(letter => char.IsDigit(letter) || letter == '@');

    private static bool IsName(string part) => char.IsLetter(part, 0);
}
