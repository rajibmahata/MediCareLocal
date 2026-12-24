using System.Text.RegularExpressions;

namespace MediCareLocal.Application.Transactions;

/// <summary>
/// Audit records and events may hold ids and names of fields, and never values. These checks stop
/// a phone number, an email address or a sentence that is passed by mistake.
/// </summary>
internal static partial class SafeText
{
    public static string Id(string value) => Check(IdPattern(), value, "an id");

    public static string Field(string value) => Check(FieldPattern(), value, "a field name");

    public static string Constant(string value) => Check(ConstantPattern(), value, "a name in UPPER_CASE");

    // The value is not in the message, because it can be the personal data that was refused.
    private static string Check(Regex pattern, string value, string expected) =>
        pattern.IsMatch(value) ? value : throw new ArgumentException($"The value is not {expected}.", nameof(value));

    // An ObjectId, or a key such as serial:... or booking.maxUpcoming. Digits alone are refused.
    [GeneratedRegex(@"\A(?:[0-9a-f]{24}|[A-Za-z][A-Za-z0-9.:_-]*)\z")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"\A[a-z][A-Za-z0-9]*(?:\.[a-z][A-Za-z0-9]*)*\z")]
    private static partial Regex FieldPattern();

    [GeneratedRegex(@"\A[A-Z][A-Z0-9_]*\z")]
    private static partial Regex ConstantPattern();
}
