using MediCareLocal.Domain.Clinics;

namespace MediCareLocal.Application.Admin;

public enum ApprovalType
{
    Clinic,
    Doctor,
}

/// <param name="Type">What waits for a decision.</param>
/// <param name="Id">Of the clinic or the doctor.</param>
/// <param name="Name">Of the clinic or the doctor.</param>
/// <param name="SubmittedAt">Since when.</param>
/// <param name="PinDistanceKm">As <see cref="Clinic.PinDistanceKm"/>. Always empty for a doctor.</param>
/// <param name="IsConfirmed">The owner or the doctor opened the invitation and gave the consent.</param>
/// <param name="HasCertificate">Of a doctor. Always false for a clinic, which needs none.</param>
public sealed record WaitingApproval(
    ApprovalType Type, string Id, string Name, DateTime SubmittedAt, double? PinDistanceKm, bool IsConfirmed, bool HasCertificate);

/// <summary>Where a page of the queue ended.</summary>
public sealed record QueuePosition(DateTime SubmittedAt, string Id);

/// <summary>Only to show it. The decision checks everything again in its own transaction.</summary>
public interface IWaitingApprovals
{
    /// <summary>PENDING clinics and doctors together. The longest wait is first, and the id decides between equal ones.</summary>
    Task<IReadOnlyList<WaitingApproval>> ReadAsync(QueuePosition? after, int limit, CancellationToken cancellationToken);

    /// <summary>Whether the owner of this clinic opened the invitation and gave the consent.</summary>
    Task<bool> IsConfirmedAsync(Clinic clinic, CancellationToken cancellationToken);
}
