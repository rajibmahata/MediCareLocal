namespace MediCareLocal.Domain.Doctors;

public enum AffiliationStatus
{
    /// <summary>A clinic asked, and the doctor has not answered yet.</summary>
    Requested,
    Active,

    /// <summary>The doctor refused, or left the clinic.</summary>
    Ended,
}

/// <summary>
/// The link between one doctor and one clinic, with the status changes of section 2 in
/// <c>docs/WORKFLOWS.md</c>. There is only one for each pair, so a clinic that asks again uses the old one.
/// </summary>
public sealed class Affiliation(string id, string clinicId, string doctorId, AffiliationStatus status, string requestedBy)
{
    public string Id { get; } = id;

    public string ClinicId { get; } = clinicId;

    public string DoctorId { get; } = doctorId;

    public AffiliationStatus Status { get; private set; } = status;

    /// <summary>The staff user of the clinic who added the doctor or asked last.</summary>
    public string RequestedBy { get; private set; } = requestedBy;

    /// <summary>For a doctor who is new here. Nobody can be asked yet, and an admin still checks the doctor.</summary>
    public static Affiliation WithNewDoctor(string id, string clinicId, string doctorId, string requestedBy) =>
        new(id, clinicId, doctorId, AffiliationStatus.Active, requestedBy);

    /// <summary>For a doctor who is here already, and who decides.</summary>
    public static Affiliation Request(string id, string clinicId, string doctorId, string requestedBy) =>
        new(id, clinicId, doctorId, AffiliationStatus.Requested, requestedBy);

    /// <summary>The clinic asks once more. Returns false when the link did not end.</summary>
    public bool RequestAgain(string requestedBy)
    {
        if (Status != AffiliationStatus.Ended)
        {
            return false;
        }

        Status = AffiliationStatus.Requested;
        RequestedBy = requestedBy;
        return true;
    }

    /// <summary>Returns false when there is no open request.</summary>
    public bool Accept()
    {
        if (Status != AffiliationStatus.Requested)
        {
            return false;
        }

        Status = AffiliationStatus.Active;
        return true;
    }

    /// <summary>The doctor refuses the request, or leaves the clinic. Returns false when the link has ended already.</summary>
    public bool End()
    {
        if (Status == AffiliationStatus.Ended)
        {
            return false;
        }

        Status = AffiliationStatus.Ended;
        return true;
    }
}
