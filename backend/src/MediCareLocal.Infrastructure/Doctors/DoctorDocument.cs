using MediCareLocal.Domain.Doctors;
using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Doctors;

internal sealed class DoctorDocument
{
    public const string Collection = CategoryRepository.Doctors;

    public ObjectId Id { get; init; }

    public required string Name { get; init; }

    public required string Slug { get; init; }

    public required ObjectId CategoryId { get; init; }

    public required string Qualification { get; init; }

    public string? Specialisation { get; init; }

    public required int ExperienceYears { get; init; }

    public required string RegistrationNumber { get; init; }

    public required string RegistrationCouncil { get; init; }

    /// <summary>See <see cref="MedicalRegistration.Key"/>.</summary>
    public required string RegistrationKey { get; init; }

    /// <summary>See <see cref="MedicalRegistration.NumberKey"/>.</summary>
    public string? RegistrationNumberKey { get; init; }

    public string? ContactNumber { get; init; }

    public bool ContactPublic { get; init; }

    public int? ConsultationFee { get; init; }

    public string? Bio { get; init; }

    public required IReadOnlyList<string> Education { get; init; }

    public required IReadOnlyList<string> Awards { get; init; }

    public required IReadOnlyList<WebLink> Links { get; init; }

    public required IReadOnlyList<string> Languages { get; init; }

    public required VerificationStatus VerificationStatus { get; init; }

    public string? VerificationReason { get; init; }

    /// <summary>The latest decision of an admin. The four fields are empty until there is one.</summary>
    public ObjectId? DecisionId { get; init; }

    public DoctorAction? Decision { get; init; }

    public ObjectId? DecidedBy { get; init; }

    public DateTime? DecidedAt { get; init; }

    // The reviews change these four, and saving a doctor leaves them alone.
    public int RatingSum { get; init; }

    public int RatingCount { get; init; }

    public int HiddenReviewCount { get; init; }

    public int HideActionsUsed { get; init; }

    public double RankScore { get; init; }

    /// <summary>Goes up with every change of a schedule, so that two changes at the same time collide.</summary>
    public int ScheduleVersion { get; init; }

    /// <summary>Since when the doctor waits for a decision, or when it did so the last time.</summary>
    public DateTime? SubmittedAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
