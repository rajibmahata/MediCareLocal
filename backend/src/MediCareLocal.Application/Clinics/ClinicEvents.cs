using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Clinics;

/// <summary>The events of <c>docs/NOTIFICATIONS.md</c> about a clinic itself.</summary>
internal static class ClinicEvents
{
    public const string SubmittedEvent = "CLINIC_SUBMITTED";
    public const string DecidedEvent = "CLINIC_DECIDED";
    public const string ClinicId = "clinicId";
    public const string DecisionId = "decisionId";

    /// <summary>The clinic waits for an admin, for the first time or again.</summary>
    public static OutboxEvent Submitted(Clinic clinic) => new(SubmittedEvent, (ClinicId, clinic.Id));

    public static OutboxEvent Decided(string clinicId, string decisionId) =>
        new(DecidedEvent, (ClinicId, clinicId), (DecisionId, decisionId));
}
