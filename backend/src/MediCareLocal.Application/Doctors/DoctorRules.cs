using FluentValidation;
using FluentValidation.Results;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>What the fields of a doctor may hold. Adding and changing share it.</summary>
internal static class DoctorRules
{
    private const int MostYears = 70;
    private const int HighestFee = 100_000;
    private const int LongestBio = 1000;
    private const int LongestEntry = 200;
    private const int MostEntries = 20;
    private const int MostLinks = 6;
    private const int LongestLabel = 40;
    private const int LongestUrl = 500;
    private const int LongestRegistration = 60;
    private const int LongestCouncil = 120;

    public static void MustBeLine<T>(this IRuleBuilderInitial<T, string> rule, int shortest, int longest) =>
        rule.Must(text => IsLine(text, longest) && text.Trim().Length >= shortest)
            .WithMessage($"{shortest} to {longest} characters on one line.");

    public static void MustBeRegistrationNumber<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(MedicalRegistration.IsGiven).WithErrorCode(nameof(ErrorCode.RegistrationNumberRequired)).WithMessage("Needed.")
            .Must(number => IsLine(number, LongestRegistration)).WithMessage($"Up to {LongestRegistration} characters on one line.");

    public static void MustBeCouncil<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(MedicalRegistration.IsGiven).WithMessage("Needed.")
            .Must(council => IsLine(council, LongestCouncil)).WithMessage($"Up to {LongestCouncil} characters on one line.");

    /// <summary>A missing registration number has an error code of its own (BR-1).</summary>
    public static Error ToDoctorError(this ValidationResult invalid)
    {
        var error = invalid.ToError();
        return invalid.Errors.Any(failure => failure.ErrorCode == nameof(ErrorCode.RegistrationNumberRequired))
            ? error with { Code = ErrorCode.RegistrationNumberRequired, Message = "A doctor needs a registration number." }
            : error;
    }

    public static void MustBeYears<T>(this IRuleBuilderInitial<T, int> rule) =>
        rule.InclusiveBetween(0, MostYears).WithMessage($"0 to {MostYears} years.");

    public static void MustBeFee<T>(this IRuleBuilderInitial<T, int> rule) =>
        rule.InclusiveBetween(0, HighestFee).WithMessage($"0 to {HighestFee} rupees.");

    public static void MustBeBio<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Must(text => text.Trim().Length <= LongestBio && !text.Any(letter => char.IsControl(letter) && letter is not ('\n' or '\r')))
            .WithMessage($"Up to {LongestBio} characters.");

    public static void MustBeEntries<T>(this IRuleBuilderInitial<T, IReadOnlyList<string>> rule) =>
        rule.Must(texts => texts.Count <= MostEntries && texts.All(text => IsLine(text, LongestEntry)))
            .WithMessage($"Up to {MostEntries} texts of 1 to {LongestEntry} characters.");

    public static void MustBeLinks<T>(this IRuleBuilderInitial<T, IReadOnlyList<WebLink>> rule) =>
        rule.Must(links => links.Count <= MostLinks && links.All(link => link is not null && IsLine(link.Label, LongestLabel) && IsSafeUrl(link.Url)))
            .WithMessage($"Up to {MostLinks} links with a name of 1 to {LongestLabel} characters and an address that starts with https.");

    private static bool IsLine(string? text, int longest) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= longest && !text.Any(char.IsControl);

    // A name before an @ in the address could make it look like another site.
    private static bool IsSafeUrl(string? url) =>
        url is { Length: <= LongestUrl }
        && url.StartsWith("https://", StringComparison.Ordinal)
        && Uri.TryCreate(url, UriKind.Absolute, out var address)
        && address.UserInfo.Length == 0;
}
