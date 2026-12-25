using MediCareLocal.Domain.Search;

namespace MediCareLocal.Domain.Clinics;

public sealed record ClinicAddress(string Line1, string? Line2, string City, string District, string State);

/// <param name="Weekday">1 is Monday and 7 is Sunday.</param>
/// <param name="Opens">In India.</param>
/// <param name="Closes">Later on the same day.</param>
public sealed record OpeningHours(int Weekday, TimeOnly Opens, TimeOnly Closes);

/// <summary>What a clinic says about itself, and may change.</summary>
public sealed record ClinicProfile
{
    /// <summary>For a new clinic. The clinic can change it.</summary>
    public const double UsualServiceRadiusKm = 5;

    /// <summary>Searches look no further than this.</summary>
    public const double MostServiceRadiusKm = 50;

    public required string Name { get; init; }

    public required string Phone { get; init; }

    public required ClinicAddress Address { get; init; }

    public required string PinCode { get; init; }

    /// <summary>The map pin that the clinic has moved to its door.</summary>
    public required Location Location { get; init; }

    public double ServiceRadiusKm { get; init; } = UsualServiceRadiusKm;

    public string? RegistrationNumber { get; init; }

    /// <summary>A day can be there more than once, for example with a morning and an evening.</summary>
    public IReadOnlyList<OpeningHours> OpeningHours { get; init; } = [];

    public IReadOnlyList<string> Languages { get; init; } = [];

    public IReadOnlyList<string> Facilities { get; init; } = [];

    /// <summary>The names of the fields that are not the same, for the audit log.</summary>
    public IEnumerable<string> DifferencesFrom(ClinicProfile other)
    {
        (string Field, bool IsSame)[] fields =
        [
            ("name", Name == other.Name),
            ("phone", Phone == other.Phone),
            ("address", Address == other.Address),
            ("pinCode", PinCode == other.PinCode),
            ("location", Location == other.Location),
            ("serviceRadiusKm", ServiceRadiusKm.Equals(other.ServiceRadiusKm)),
            ("registrationNumber", RegistrationNumber == other.RegistrationNumber),
            ("openingHours", OpeningHours.SequenceEqual(other.OpeningHours)),
            ("languages", Languages.SequenceEqual(other.Languages)),
            ("facilities", Facilities.SequenceEqual(other.Facilities)),
        ];
        return fields.Where(field => !field.IsSame).Select(field => field.Field);
    }
}
