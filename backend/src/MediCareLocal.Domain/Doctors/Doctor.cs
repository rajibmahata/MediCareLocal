namespace MediCareLocal.Domain.Doctors;

public enum VerificationStatus
{
    Pending,
    Verified,
    Rejected,
    Suspended,

    /// <summary>The doctor withdrew the consent for the account. Nobody can find the doctor.</summary>
    Closed,
}

/// <summary>What an admin compares with the certificate.</summary>
public sealed record DoctorIdentity(string Name, string CategoryId, string Qualification, string? Specialisation, MedicalRegistration Registration);

/// <summary>A doctor, with the status changes of section 2 in <c>docs/WORKFLOWS.md</c>. Only a VERIFIED doctor is public.</summary>
public sealed class Doctor(
    string id,
    string slug,
    DoctorIdentity identity,
    DoctorProfile profile,
    VerificationStatus status,
    string? statusReason,
    int hidesUsed)
{
    public string Id { get; } = id;

    /// <summary>The name in the public web address. It is unique.</summary>
    public string Slug { get; } = slug;

    public DoctorIdentity Identity { get; } = identity;

    public DoctorProfile Profile { get; private set; } = profile;

    public VerificationStatus Status { get; private set; } = status;

    /// <summary>Why an admin rejected or suspended the doctor. As for a clinic, it stays when the doctor closes and comes back.</summary>
    public string? StatusReason { get; } = statusReason;

    /// <summary>How many of the 10 hides of reviews are gone.</summary>
    public int HidesUsed { get; } = hidesUsed;

    public static Doctor Add(string id, DoctorIdentity identity, DoctorProfile profile) =>
        new(id, PublicSlug.Of(identity.Name, id, "doctor"), identity, profile, VerificationStatus.Pending, statusReason: null, hidesUsed: 0);

    /// <summary>Returns false, and changes nothing, when the account is closed.</summary>
    public bool Change(DoctorProfile profile)
    {
        if (Status == VerificationStatus.Closed)
        {
            return false;
        }

        Profile = profile;
        return true;
    }

    /// <summary>The consent was withdrawn, so the listing ends whatever the status was. Returns false when it is closed already.</summary>
    public bool Close()
    {
        if (Status == VerificationStatus.Closed)
        {
            return false;
        }

        Status = VerificationStatus.Closed;
        return true;
    }

    /// <summary>The consent was given again. An admin decides again too. Returns false when the account is not closed.</summary>
    public bool Reopen()
    {
        if (Status != VerificationStatus.Closed)
        {
            return false;
        }

        Status = VerificationStatus.Pending;
        return true;
    }
}
