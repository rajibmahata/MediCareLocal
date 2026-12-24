namespace MediCareLocal.Domain.Doctors;

/// <summary>
/// The proof of the registration of one doctor. Only admins see the file, and it lives outside the database.
/// A new upload replaces the old one.
/// </summary>
/// <param name="Id">Of the record.</param>
/// <param name="DoctorId">Whose certificate it is.</param>
/// <param name="StorageKey">The random name of the file. It says nothing about the doctor.</param>
/// <param name="ContentType">What the content of the file is, whatever its name said.</param>
/// <param name="Sha256">Of the file before the encryption, in hex.</param>
/// <param name="UploadedAt">In UTC.</param>
/// <param name="DeleteAfter">Empty until an admin decides.</param>
public sealed record Certificate(
    string Id, string DoctorId, string StorageKey, string ContentType, string Sha256, DateTime UploadedAt, DateTime? DeleteAfter)
{
    public static readonly TimeSpan KeptAfterDecision = TimeSpan.FromDays(30);

    /// <summary>False when it waits for its deletion, so nobody opens it any more.</summary>
    public bool IsThere(DateTime now) => DeleteAfter is null || DeleteAfter > now;
}
