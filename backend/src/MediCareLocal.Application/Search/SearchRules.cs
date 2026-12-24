using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Search;

internal static class SearchRules
{
    public const string AreaTextProblem = "2 to 80 characters, with a letter or a digit.";

    /// <summary>
    /// The order of names skips invisible signs, so a text of only those would be the start of every name.
    /// </summary>
    /// <param name="text">Without spaces around it.</param>
    public static bool IsAreaText(string text) => text.Length is >= 2 and <= 80 && text.Any(char.IsLetterOrDigit);

    public static Error Invalid(string field, string problem) => new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { [field] = problem },
    };
}
