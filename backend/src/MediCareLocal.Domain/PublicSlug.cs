using System.Globalization;
using System.Text;

namespace MediCareLocal.Domain;

internal static class PublicSlug
{
    private const int LongestName = 60;
    private const int IdPart = 10;

    /// <summary>
    /// <c>Sen Clinic</c> is <c>sen-clinic-65f0c0ffee</c>. The part of the random id keeps two with the
    /// same name apart. A name without Latin letters gets the fallback, such as <c>clinic-65f0c0ffee</c>.
    /// </summary>
    public static string Of(string name, string id, string fallback)
    {
        var text = new StringBuilder();
        foreach (var letter in name.Normalize(NormalizationForm.FormD).Where(letter =>
            CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark))
        {
            if (char.IsAsciiLetterOrDigit(letter))
            {
                text.Append(char.ToLowerInvariant(letter));
            }
            else if (text.Length > 0 && text[^1] != '-')
            {
                text.Append('-');
            }
        }

        var readable = text.ToString(0, Math.Min(text.Length, LongestName)).Trim('-');
        return $"{(readable.Length > 0 ? readable : fallback)}-{id[..IdPart]}";
    }
}
