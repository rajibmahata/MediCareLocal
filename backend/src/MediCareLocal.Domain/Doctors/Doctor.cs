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
    int hidesUsed,
    DoctorDecision? lastDecision = null,
    DateTime? submittedAt = null)
{
    public string Id { get; } = id;

    /// <summary>The name in the public web address. It is unique.</summary>
    public string Slug { get; private set; } = slug;

    public DoctorIdentity Identity { get; private set; } = identity;

    public DoctorProfile Profile { get; private set; } = profile;

    public VerificationStatus Status { get; private set; } = status;

    /// <summary>Why an admin rejected or suspended the doctor. As for a clinic, it stays when the doctor closes and comes back.</summary>
    public string? StatusReason { get; private set; } = statusReason;

    /// <summary>The latest decision of an admin. Empty until there is one.</summary>
    public DoctorDecision? LastDecision { get; private set; } = lastDecision;

    /// <summary>Since when the doctor waits for a decision, or when they did so the last time.</summary>
    public DateTime? SubmittedAt { get; private set; } = submittedAt;

    /// <summary>How many of the 10 hides of reviews are gone.</summary>
    public int HidesUsed { get; } = hidesUsed;

    public static Doctor Add(string id, DoctorIdentity identity, DoctorProfile profile, DateTime now) =>
        new(id, PublicSlug.Of(identity.Name, id, "doctor"), identity, profile, VerificationStatus.Pending, statusReason: null, hidesUsed: 0, submittedAt: now);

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

    /// <summary>
    /// Changes what an admin compares with the certificate, so a VERIFIED or REJECTED doctor needs a new decision.
    /// Returns false, and changes nothing, for a SUSPENDED doctor, who could leave the suspension this way, and
    /// for a closed one.
    /// </summary>
    public bool Correct(string name, MedicalRegistration registration, DateTime now)
    {
        if (Status is VerificationStatus.Suspended or VerificationStatus.Closed)
        {
            return false;
        }

        if (name == Identity.Name && registration == Identity.Registration)
        {
            return true;
        }

        if (name != Identity.Name)
        {
            Slug = PublicSlug.Of(name, Id, "doctor");
        }

        Identity = Identity with { Name = name, Registration = registration };
        ReturnToPending(now);
        return true;
    }

    /// <summary>
    /// A new certificate came in, which answers a rejection. Returns false when no admin is going to look at it:
    /// the doctor is VERIFIED, SUSPENDED or CLOSED.
    /// </summary>
    public bool ReceiveCertificate(DateTime now)
    {
        if (Status is not (VerificationStatus.Pending or VerificationStatus.Rejected))
        {
            return false;
        }

        ReturnToPending(now);
        return true;
    }

    /// <summary>
    /// Carries out the decision of an admin. Returns false, and changes nothing, when the workflow has no
    /// such arrow from the current status.
    /// </summary>
    /// <param name="decision">Who decides what, and when.</param>
    /// <param name="reason">Needed to reject and to suspend. The others remove the old reason.</param>
    public bool Decide(DoctorDecision decision, string? reason)
    {
        var needsReason = NeedsReason(decision.Action);
        if (needsReason && string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("This decision needs a reason.", nameof(reason));
        }

        VerificationStatus? next = (Status, decision.Action) switch
        {
            (VerificationStatus.Pending, DoctorAction.Approve) => VerificationStatus.Verified,
            (VerificationStatus.Pending, DoctorAction.Reject) => VerificationStatus.Rejected,
            (VerificationStatus.Verified, DoctorAction.Suspend) => VerificationStatus.Suspended,
            (VerificationStatus.Suspended, DoctorAction.Restore) => VerificationStatus.Verified,
            _ => null,
        };
        if (next is null)
        {
            return false;
        }

        Status = next.Value;
        StatusReason = needsReason ? reason : null;
        LastDecision = decision;
        return true;
    }

    public static bool NeedsReason(DoctorAction action) => action is DoctorAction.Reject or DoctorAction.Suspend;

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
    public bool Reopen(DateTime now)
    {
        if (Status != VerificationStatus.Closed)
        {
            return false;
        }

        Status = VerificationStatus.Pending;
        SubmittedAt = now;
        return true;
    }

    // The reason of a rejection is answered. A PENDING doctor can still have the reason of an old suspension,
    // which stays for the admin who decides next. Such a doctor also keeps the place in the queue.
    private void ReturnToPending(DateTime now)
    {
        if (Status != VerificationStatus.Pending)
        {
            SubmittedAt = now;
        }

        if (Status == VerificationStatus.Rejected)
        {
            StatusReason = null;
        }

        Status = VerificationStatus.Pending;
    }
}
