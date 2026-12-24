namespace MediCareLocal.Domain.Doctors;

/// <param name="Label">What people read.</param>
/// <param name="Url">Starts with https.</param>
public sealed record WebLink(string Label, string Url);

/// <summary>What a doctor says about themselves, and may change without a new check by an admin.</summary>
public sealed record DoctorProfile
{
    public required int ExperienceYears { get; init; }

    public string? ContactNumber { get; init; }

    /// <summary>Only the doctor can allow this, never the clinic.</summary>
    public bool ContactPublic { get; init; }

    /// <summary>In rupees, as information. The patient pays at the clinic.</summary>
    public int? ConsultationFee { get; init; }

    public string? Bio { get; init; }

    public IReadOnlyList<string> Education { get; init; } = [];

    public IReadOnlyList<string> Awards { get; init; } = [];

    public IReadOnlyList<WebLink> Links { get; init; } = [];

    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>The names of the fields that are not the same, for the audit log.</summary>
    public IEnumerable<string> DifferencesFrom(DoctorProfile other)
    {
        (string Field, bool IsSame)[] fields =
        [
            ("experienceYears", ExperienceYears == other.ExperienceYears),
            ("contactNumber", ContactNumber == other.ContactNumber),
            ("contactPublic", ContactPublic == other.ContactPublic),
            ("consultationFee", ConsultationFee == other.ConsultationFee),
            ("bio", Bio == other.Bio),
            ("education", Education.SequenceEqual(other.Education)),
            ("awards", Awards.SequenceEqual(other.Awards)),
            ("links", Links.SequenceEqual(other.Links)),
            ("languages", Languages.SequenceEqual(other.Languages)),
        ];
        return fields.Where(field => !field.IsSame).Select(field => field.Field);
    }
}
