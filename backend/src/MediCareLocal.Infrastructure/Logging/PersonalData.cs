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

    // A field is personal when one of the words of its name is here: OtpCode, patient_email.
    private static readonly HashSet<string> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        "phone", "phones", "mobile", "whatsapp", "email", "emails", "otp", "totp", "password", "passwords", "secret",
        "token", "tokens", "jwt", "cookie", "cookies", "authorization", "certificate",
    };

    // Too common as a part of other names, such as StatusCode or HealthCheckName.
    private static readonly HashSet<string> WholeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "name", "firstname", "lastname", "fullname", "displayname", "authordisplayname", "patientname", "doctorname",
        "clinicname", "staffname", "username", "recipientname", "contactname", "contactnumber", "code", "text", "subject", "body",
    };

    public static bool IsPersonalField(string name) =>
        WholeNames.Contains(name.Replace("_", "", StringComparison.Ordinal))
        || WordPattern().Matches(name).Any(word => Words.Contains(word.Value));

    /// <summary>Replaces personal data inside a text, such as the message of an exception.</summary>
    public static string RemoveFrom(string text)
    {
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
    [GeneratedRegex("""(?<!\w)(?<name>[A-Za-z][A-Za-z0-9_]*)"?\s?[:=]\s?(?<value>"[^"\r\n]*"|[^",;&{}\[\]\r\n]+)""")]
    private static partial Regex FieldPattern();

    [GeneratedRegex(@"://[^/\s@]+@")]
    private static partial Regex LoginInAddressPattern();

    [GeneratedRegex(@"[A-Za-z0-9._%+-]{1,64}(?:@|%40)[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+")]
    private static partial Regex EmailPattern();

    // Indian mobile numbers, with or without the country code. Not part of an id or a longer number.
    [GeneratedRegex(@"(?<![A-Za-z0-9.-])(?:\+|%2B)?(?:91[\s-]?|0)?[6-9]\d{4}[\s-]?\d{5}(?![A-Za-z0-9-])")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"\beyJ[\w-]+\.[\w-]+(?:\.[\w-]*)?|\bBearer\s+\S+", RegexOptions.IgnoreCase)]
    private static partial Regex TokenPattern();
}
