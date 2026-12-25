namespace MediCareLocal.Domain.Reviews;

/// <summary>What a patient says in public about one visit. The rating counts for good, the text and the name can go.</summary>
/// <param name="Id">The id of the review.</param>
/// <param name="BookingId">The visit. It has one review.</param>
/// <param name="PatientId">Who wrote it.</param>
/// <param name="DoctorId">Who it is about.</param>
/// <param name="ClinicId">Where the visit was.</param>
/// <param name="Rating">1 to 5.</param>
/// <param name="Text">Plain text, never HTML. Empty when there is none, or when the patient has withdrawn the consent.</param>
/// <param name="AuthorDisplayName">See <see cref="ReviewAuthor"/>. Empty when the patient has withdrawn the consent.</param>
/// <param name="Visible">False when the doctor or the clinic hides it. The rating still counts.</param>
/// <param name="CreatedAt">In UTC.</param>
/// <param name="Reply">The latest one. Empty when nobody has replied, or when the patient has withdrawn the consent.</param>
public sealed record Review(
    string Id,
    string BookingId,
    string PatientId,
    string DoctorId,
    string ClinicId,
    int Rating,
    string? Text,
    string? AuthorDisplayName,
    bool Visible,
    DateTime CreatedAt,
    ReviewReply? Reply = null);
