using MediCareLocal.Domain.Search;

namespace MediCareLocal.Domain.Clinics;

public enum ClinicStatus
{
    Pending,
    Active,
    Rejected,
    Suspended,

    /// <summary>The clinic withdrew the consent for its account. Nobody can find it.</summary>
    Closed,
}

/// <summary>A clinic, with the status changes of section 1 in <c>docs/WORKFLOWS.md</c>. Only an ACTIVE clinic is public.</summary>
public sealed class Clinic(
    string id,
    string slug,
    string email,
    ClinicProfile profile,
    double? pinDistanceKm,
    ClinicStatus status,
    string? statusReason,
    ClinicDecision? lastDecision = null,
    DateTime? submittedAt = null)
{
    /// <summary>A map pin that is further away from the centre of the PIN code is shown to the admin.</summary>
    public const double FarFromPinCentreKm = 10;

    public string Id { get; } = id;

    /// <summary>The name in the public web address. It is unique.</summary>
    public string Slug { get; private set; } = slug;

    /// <summary>Of the owner, who also logs in with it.</summary>
    public string Email { get; } = email;

    public ClinicProfile Profile { get; private set; } = profile;

    /// <summary>From the map pin to the centre of the PIN code. Empty when no area of the PIN code has a location.</summary>
    public double? PinDistanceKm { get; private set; } = pinDistanceKm;

    public ClinicStatus Status { get; private set; } = status;

    /// <summary>
    /// Why an admin rejected or suspended the clinic. It stays when the clinic closes and comes back, so
    /// that a suspended clinic cannot hide it from the admin who decides next.
    /// </summary>
    public string? StatusReason { get; private set; } = statusReason;

    /// <summary>The latest decision of an admin. Empty until there is one.</summary>
    public ClinicDecision? LastDecision { get; private set; } = lastDecision;

    /// <summary>Since when the clinic waits for a decision, or when it did so the last time.</summary>
    public DateTime? SubmittedAt { get; private set; } = submittedAt;

    public bool IsFarFromPinCentre => PinDistanceKm > FarFromPinCentreKm;

    /// <param name="id">The new id.</param>
    /// <param name="email">Of the owner.</param>
    /// <param name="profile">What the clinic told us.</param>
    /// <param name="pinCentre">The centre of the PIN code, when it is known.</param>
    /// <param name="now">The wait for a decision starts here.</param>
    public static Clinic Register(string id, string email, ClinicProfile profile, Location? pinCentre, DateTime now) =>
        new(
            id,
            PublicSlug.Of(profile.Name, id, "clinic"),
            email,
            profile,
            DistanceKm(profile, pinCentre),
            ClinicStatus.Pending,
            statusReason: null,
            submittedAt: now);

    /// <summary>
    /// Changes the profile. An admin approves the name and the PIN code, so those stay as they are after
    /// the approval, and the map pin stays near the PIN code. Otherwise an approved clinic could move to
    /// another city. Returns false, and changes nothing, when the status does not allow it.
    /// </summary>
    public bool Change(ClinicProfile profile, Location? pinCentre)
    {
        var isInReview = Status is ClinicStatus.Pending or ClinicStatus.Rejected;
        var changesIdentity = profile.Name != Profile.Name || profile.PinCode != Profile.PinCode;
        var distanceKm = DistanceKm(profile, pinCentre);
        var movesAway = profile.Location != Profile.Location && distanceKm > FarFromPinCentreKm;
        if (Status == ClinicStatus.Closed || (!isInReview && (changesIdentity || movesAway)))
        {
            return false;
        }

        if (profile.Name != Profile.Name)
        {
            Slug = PublicSlug.Of(profile.Name, Id, "clinic");
        }

        Profile = profile;
        PinDistanceKm = distanceKm;
        return true;
    }

    /// <summary>Asks for a new decision after a rejection. Returns false in every other status.</summary>
    public bool Resubmit(Location? pinCentre, DateTime now)
    {
        if (Status != ClinicStatus.Rejected)
        {
            return false;
        }

        Status = ClinicStatus.Pending;
        SubmittedAt = now;
        StatusReason = null;
        PinDistanceKm = DistanceKm(Profile, pinCentre);
        return true;
    }

    /// <summary>
    /// Carries out the decision of an admin. Returns false, and changes nothing, when the workflow has no
    /// such arrow from the current status.
    /// </summary>
    /// <param name="decision">Who decides what, and when.</param>
    /// <param name="reason">Needed to reject and to suspend. The others remove the old reason.</param>
    public bool Decide(ClinicDecision decision, string? reason)
    {
        var needsReason = NeedsReason(decision.Action);
        if (needsReason && string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("This decision needs a reason.", nameof(reason));
        }

        ClinicStatus? next = (Status, decision.Action) switch
        {
            (ClinicStatus.Pending, ClinicAction.Approve) => ClinicStatus.Active,
            (ClinicStatus.Pending, ClinicAction.Reject) => ClinicStatus.Rejected,
            (ClinicStatus.Active, ClinicAction.Suspend) => ClinicStatus.Suspended,
            (ClinicStatus.Suspended, ClinicAction.Restore) => ClinicStatus.Active,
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

    public static bool NeedsReason(ClinicAction action) => action is ClinicAction.Reject or ClinicAction.Suspend;

    /// <summary>The consent was withdrawn, so the listing ends whatever the status was. Returns false when it is closed already.</summary>
    public bool Close()
    {
        if (Status == ClinicStatus.Closed)
        {
            return false;
        }

        Status = ClinicStatus.Closed;
        return true;
    }

    /// <summary>The consent was given again. An admin decides again too. Returns false when the clinic is not closed.</summary>
    public bool Reopen(DateTime now)
    {
        if (Status != ClinicStatus.Closed)
        {
            return false;
        }

        Status = ClinicStatus.Pending;
        SubmittedAt = now;
        return true;
    }

    private static double? DistanceKm(ClinicProfile profile, Location? pinCentre) =>
        pinCentre is null ? null : profile.Location.DistanceKmTo(pinCentre);
}
