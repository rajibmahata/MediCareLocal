using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MediCareLocal.Infrastructure.Logging;

/// <summary>
/// Recognises personal data and secrets, by the name of a field and by the look of a text.
/// It cannot see a name in the middle of a sentence, so it is a safety net only. The rule stays: log ids, never a name, phone, email, code or token.
/// </summary>
internal static partial class PersonalData
{
    public const string Removed = "[removed]";

    // Long texts cost time, and a caller can send them, for example as an address that does not exist.
    private const int MaxText = 2 * 1024;
    private const int MaxExceptionText = 16 * 1024;

    // A field is personal when its name has one of these parts: patient_email, phonenumber, ApiKey.
    private static readonly string[] Parts =
        ["phone", "email", "whatsapp", "password", "secret", "token", "cookie", "authorization", "apikey", "signingkey", "encryptionkey", "credential"];

    // These are too short to look for inside other words: OtpCode, but not hotplug.
    private static readonly HashSet<string> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        "mobile", "otp", "totp", "jwt", "certificate",
    };

    // Too common as a part of other names, such as StatusCode or HealthCheckName.
    private static readonly HashSet<string> WholeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "name", "firstname", "lastname", "fullname", "displayname", "authordisplayname", "patientname", "doctorname",
        "clinicname", "staffname", "username", "recipientname", "contactname", "ownername", "contactnumber", "code", "text", "subject", "body",
    };

    public static bool IsPersonalField(string name)
    {
        var joined = name.Replace("_", "", StringComparison.Ordinal);
        return WholeNames.Contains(joined)
            || Parts.Any(part => joined.Contains(part, StringComparison.OrdinalIgnoreCase))
            || WordPattern().Matches(name).Any(word => Words.Contains(word.Value));
    }

    /// <summary>The type, message and place of an exception, without personal data.</summary>
    public static string RemoveFrom(Exception exception) => RemoveFrom(exception.ToString(), MaxExceptionText);

    /// <summary>Replaces personal data inside a text, such as the message of an exception.</summary>
    public static string RemoveFrom(string text) => RemoveFrom(text, MaxText);

    private static string RemoveFrom(string text, int maxLength)
    {
        if (text.Length > maxLength)
        {
            text = text[..maxLength] + " [cut]";
        }

        text = DuplicateKeyPattern().Replace(text, "$1{ " + Removed + " }");
        text = RemoveFieldValues(text);
        text = LoginInAddressPattern().Replace(text, "://" + Removed + "@");
        text = EmailPattern().Replace(text, Removed);
        text = PhonePattern().Replace(text, Removed);
        return TokenPattern().Replace(text, Removed);
    }

    public static bool IsPersonalNumber(IFormattable number) =>
        PhonePattern().IsMatch(number.ToString(null, CultureInfo.InvariantCulture));

    private static string RemoveFieldValues(string text)
    {
        var clean = new StringBuilder();
        var position = 0;
        for (var field = FieldPattern().Match(text); field.Success; field = FieldPattern().Match(text, position))
        {
            // The value of another field can hold a personal one, as in "Error: name=...", so it is searched too.
            var valueStart = field.Groups["value"].Index;
            clean.Append(text, position, valueStart - position);
            position = valueStart;
            if (IsPersonalField(field.Groups["name"].Value))
            {
                clean.Append(Removed);
                position += field.Groups["value"].Length;
            }
        }

        return clean.Append(text, position, text.Length - position).ToString();
    }

    // PatientEmail, patient_email and OTPCode are two words each.
    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+")]
    private static partial Regex WordPattern();

    // MongoDB repeats the stored values when a unique index refuses a document.
    [GeneratedRegex(@"(dup key: )\{[^\r\n]*\}")]
    private static partial Regex DuplicateKeyPattern();

    // name = value, name: value, "name":"value" and name=value, as in records, JSON and web addresses.
    [GeneratedRegex("""(?<!\w)(?<name>[A-Za-z][A-Za-z0-9_]*)\\?["']?\s?[:=]\s?(?<value>\\"[^"\r\n]*"|"(?:\\.|[^"\\\r\n])*"|[^",;&{}\[\]\r\n]+)""")]
    private static partial Regex FieldPattern();

    [GeneratedRegex(@"://[^/\s@]+@")]
    private static partial Regex LoginInAddressPattern();

    [GeneratedRegex(@"[A-Za-z0-9._%+-]{1,64}(?:@|%40)[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+")]
    private static partial Regex EmailPattern();

    // Indian mobile numbers in any grouping, with or without the country code. Not part of an id,
    // a decimal or a longer number.
    [GeneratedRegex(@"(?<![A-Za-z0-9])(?<!\d\.)(?:\+|%2B|00)?(?:91[\s-]?|0)?[6-9](?:[\s-]?\d){9}(?![A-Za-z0-9])")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"\beyJ[\w-]+\.[\w-]+(?:\.[\w-]*)?|\bBearer\s+\S+|\bBasic\s+[A-Za-z0-9+/=]{8,}", RegexOptions.IgnoreCase)]
    private static partial Regex TokenPattern();
}
