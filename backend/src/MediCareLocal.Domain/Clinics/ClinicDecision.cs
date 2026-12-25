namespace MediCareLocal.Domain.Clinics;

public enum ClinicAction
{
    Approve,
    Reject,
    Suspend,
    Restore,
}

/// <summary>What an admin decided about a clinic. The reason is in <see cref="Clinic.StatusReason"/>.</summary>
/// <param name="Id">The message about this decision names it, so that it is not sent after a newer one.</param>
/// <param name="Action">What was decided.</param>
/// <param name="By">The id of the admin.</param>
/// <param name="At">When, in UTC.</param>
public sealed record ClinicDecision(string Id, ClinicAction Action, string By, DateTime At);
