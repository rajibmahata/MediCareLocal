using System.Globalization;
using FluentValidation;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Clinics;

/// <summary>A point as it was sent. It is not sure yet that it is in India.</summary>
public sealed record MapPin(double Latitude, double Longitude)
{
    internal Location? ToLocation() => Location.InIndia(Latitude, Longitude);
}

/// <param name="Weekday">1 is Monday and 7 is Sunday.</param>
/// <param name="Opens">Such as 09:30.</param>
/// <param name="Closes">Such as 13:00.</param>
public sealed record OpeningTimes(int Weekday, string Opens, string Closes)
{
    /// <summary>Nothing when this is not a day with an opening and a later closing time.</summary>
    internal OpeningHours? ToHours() =>
        Weekday is >= 1 and <= 7 && TimeOf(Opens) is { } opens && TimeOf(Closes) is { } closes && opens < closes
            ? new OpeningHours(Weekday, opens, closes)
            : null;

    private static TimeOnly? TimeOf(string text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
}

/// <summary>What the fields of a clinic may hold. Registration and changes share it.</summary>
internal static class ClinicRules
{
    private const int LongestLine = 200;
    private const int LongestPlace = 80;
    private const int LongestRegistrationNumber = 60;
    private const int LongestReason = 500;
    private const int LongestListText = 60;
    private const int LongestList = 30;

    // Two or three times a day on every day is usual. More than this is a mistake.
    private const int MostOpeningTimes = 28;

    public static void MustBeClinicName<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Needed.")
            .Must(name => name.Trim().Length is >= 2 and <= 120).WithMessage("2 to 120 characters.")
            .Must(IsOneLine).WithMessage("Text on one line.");

    public static void MustBePinCode<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.NotNull().Matches(@"\A[1-9][0-9]{5}\z").WithMessage("Six digits, and not starting with 0.");

    public static void MustBeInIndia<T>(this IRuleBuilderInitial<T, MapPin> rule) =>
        rule.Must(pin => pin?.ToLocation() is not null).WithMessage("A point in India.");

    public static void MustBeServiceRadius<T>(this IRuleBuilderInitial<T, double?> rule) =>
        rule.InclusiveBetween(1, ClinicProfile.MostServiceRadiusKm).WithMessage($"1 to {ClinicProfile.MostServiceRadiusKm} km.");

    public static void MustBeRegistrationNumber<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Must(number => number.Trim().Length <= LongestRegistrationNumber && IsOneLine(number))
            .WithMessage($"Up to {LongestRegistrationNumber} characters on one line.");

    public static void MustBeReason<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Must(reason => reason.Trim().Length <= LongestReason && IsOneLine(reason))
            .WithMessage($"Up to {LongestReason} characters on one line.");

    public static void MustBeShortTexts<T>(this IRuleBuilderInitial<T, IReadOnlyList<string>> rule) =>
        rule.Must(texts => texts.Count <= LongestList && texts.All(text => IsText(text, LongestListText)))
            .WithMessage($"Up to {LongestList} texts of 1 to {LongestListText} characters.");

    public static void MustBeOpeningTimes<T>(this IRuleBuilderInitial<T, IReadOnlyList<OpeningTimes>> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(times => times.Count <= MostOpeningTimes).WithMessage($"Up to {MostOpeningTimes} opening times.")
            .Must(times => times.All(time => time?.ToHours() is not null))
            .WithMessage("A weekday from 1 to 7, and times such as 09:30, where the clinic closes later on the same day.")
            .Must(HaveNoOverlap).WithMessage("Two opening times of one day overlap.");

    internal static bool IsText(string? text, int longest) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= longest && IsOneLine(text);

    private static bool IsOneLine(string text) => !text.Any(char.IsControl);

    private static bool HaveNoOverlap(IReadOnlyList<OpeningTimes> times) =>
        times.Select(time => time.ToHours()!)
            .GroupBy(hours => hours.Weekday)
            .Select(day => day.OrderBy(hours => hours.Opens).ToList())
            .All(day => day.Zip(day.Skip(1)).All(pair => pair.First.Closes <= pair.Second.Opens));

    internal sealed class AddressValidator : AbstractValidator<ClinicAddress>
    {
        public AddressValidator()
        {
            RuleFor(address => address.Line1).Must(line => IsText(line, LongestLine)).WithMessage($"1 to {LongestLine} characters.");
            RuleFor(address => address.Line2)
                .Must(line => string.IsNullOrWhiteSpace(line) || IsText(line, LongestLine)).WithMessage($"Up to {LongestLine} characters.");
            RuleFor(address => address.City).Must(IsPlace).WithMessage($"1 to {LongestPlace} characters.");
            RuleFor(address => address.District).Must(IsPlace).WithMessage($"1 to {LongestPlace} characters.");
            RuleFor(address => address.State).Must(IsPlace).WithMessage($"1 to {LongestPlace} characters.");
        }

        private static bool IsPlace(string text) => IsText(text, LongestPlace);
    }
}

internal static class ClinicText
{
    public static ClinicAddress Trimmed(this ClinicAddress address) => new(
        address.Line1.Trim(), OrNothing(address.Line2), address.City.Trim(), address.District.Trim(), address.State.Trim());

    /// <summary>Without spaces around it. An empty text is nothing.</summary>
    public static string? OrNothing(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Each text once.</summary>
    public static IReadOnlyList<string> Tidy(IReadOnlyList<string> texts) => [.. texts.Select(text => text.Trim()).Distinct()];
}
