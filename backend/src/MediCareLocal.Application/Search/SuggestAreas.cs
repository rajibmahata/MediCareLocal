using System.Globalization;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

/// <summary>Areas for a person who is typing a PIN code or a name.</summary>
public sealed class SuggestAreasHandler(IAreaDirectory directory)
{
    private const int MostAreas = 10;
    private const int MostDigits = 6;

    public async Task<Result<IReadOnlyList<PinArea>>> HandleAsync(string text, CancellationToken cancellationToken)
    {
        text = text.Trim();
        if (!SearchRules.IsAreaText(text))
        {
            return SearchRules.Invalid("q", SearchRules.AreaTextProblem);
        }

        return Result.Success(text.All(char.IsAsciiDigit)
            ? text.Length > MostDigits ? [] : await directory.StartingWithDigitsAsync(text, MostAreas, cancellationToken)
            : await AreaNames.FindAsync(directory, text, MostAreas, cancellationToken));
    }
}

internal static class AreaNames
{
    // Every word costs time in the database, and no place needs more.
    private const int MostWords = 6;

    /// <summary>Names that start with the text come first. Areas that have its words elsewhere fill up the list.</summary>
    public static async Task<IReadOnlyList<PinArea>> FindAsync(
        IAreaDirectory directory, string text, int most, CancellationToken cancellationToken)
    {
        var areas = await directory.StartingWithNameAsync(text, most, cancellationToken);
        var words = WordsOf(text);
        if (areas.Count == most || words.Count == 0)
        {
            return areas;
        }

        var others = await directory.WithWordsAsync(words, most, cancellationToken);
        return [.. areas.Concat(others).DistinctBy(area => area.Key).Take(most)];
    }

    // Only letters and digits, so that no sign has a special meaning for the database. Marks belong to
    // letters in Indian scripts.
    public static List<string> WordsOf(string text) =>
        [.. new string([.. text.Select(sign => char.IsLetterOrDigit(sign) || IsMark(sign) ? sign : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MostWords)];

    private static bool IsMark(char sign) => char.GetUnicodeCategory(sign)
        is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
}
