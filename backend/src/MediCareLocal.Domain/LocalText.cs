namespace MediCareLocal.Domain;

/// <summary>A text by language. English is always there, and stands in for a language that is null.</summary>
public sealed record LocalText(
    string En, string? Hi = null, string? Bn = null, string? Ta = null, string? Te = null, string? Mr = null)
{
    /// <summary>Without spaces around the texts. A translation that is empty counts as missing.</summary>
    public LocalText Trimmed()
    {
        return new(En.Trim(), Clean(Hi), Clean(Bn), Clean(Ta), Clean(Te), Clean(Mr));

        static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
