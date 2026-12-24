using System.Reflection;
using System.Text.Json;
using MediCareLocal.Domain;

namespace MediCareLocal.Application.Privacy;

/// <summary>What a person reads before they agree. The parts are those of section 3 in <c>docs/SECURITY_PRIVACY.md</c>.</summary>
public sealed record ConsentNotice(
    string Purpose, string Version, Locale Locale, string Title, string Data, string Use, string Withdraw, string Complain);

/// <summary>
/// The notices, one file for each version in the folder <c>Notices</c>. Consent records point to a
/// version, so the file of a version that people have seen is never changed or deleted. For a new
/// text, add a file with a later date as its name. The latest file is the current one.
/// </summary>
public static class ConsentNotices
{
    internal const string WrongVersion = "The current version of the notice.";
    internal const string WrongLocale = "A language that has a notice.";

    private const string Folder = "Notices/";

    private static readonly Assembly Source = typeof(ConsentNotices).Assembly;

    /// <summary>Every version, the oldest first.</summary>
    public static IReadOnlyList<string> Versions { get; } =
    [
        .. Source.GetManifestResourceNames()
            .Where(name => name.StartsWith(Folder, StringComparison.Ordinal))
            .Select(name => name[Folder.Length..])
            .Order(StringComparer.Ordinal),
    ];

    public static string CurrentVersion { get; } = Versions[^1];

    /// <summary>The current notice of every purpose in every language.</summary>
    public static IReadOnlyList<ConsentNotice> Current { get; } = Read(CurrentVersion);

    /// <summary>Other languages of the app have no notice yet, so nobody can agree in them.</summary>
    public static bool IsWrittenIn(Locale locale) => Current.Any(notice => notice.Locale == locale);

    public static IReadOnlyList<ConsentNotice> Read(string version)
    {
        using var file = Source.GetManifestResourceStream(Folder + version)
            ?? throw new ArgumentException("There is no notice with this version.", nameof(version));
        var purposes = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Text>>>(file, JsonSerializerOptions.Web)!;
        return
        [
            .. purposes.SelectMany(purpose => purpose.Value.Select(text => new ConsentNotice(
                purpose.Key,
                version,
                Enum.Parse<Locale>(text.Key, ignoreCase: true),
                text.Value.Title,
                text.Value.Data,
                text.Value.Use,
                text.Value.Withdraw,
                text.Value.Complain))),
        ];
    }

    private sealed record Text(string Title, string Data, string Use, string Withdraw, string Complain);
}
