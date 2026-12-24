using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <summary>
/// The consent <c>staff_account</c> of the owner of a clinic. A withdrawal closes the clinic in the same
/// transaction, so its listing ends at once. Giving it again sends the clinic back to the admins.
/// </summary>
public sealed class StaffConsent(
    IConsentRepository consents, IStaffUserRepository staff, IClinicRepository clinics, IOtpRepository sendLimits, ISecrets secrets, TimeProvider time)
{
    // Doctors do not exist yet, so a withdrawal could not end the listing as the notice promises. DOC-02 opens it.
    private static readonly Error DoctorsNotBuilt = new(ErrorCode.InvalidStateChange, "This consent cannot be changed yet.");

    internal async Task<Result<Consent>> SetAsync(
        ITransaction transaction, string staffUserId, SetConsent request, CancellationToken cancellationToken)
    {
        var user = await staff.FindAsync(staffUserId, cancellationToken);
        if (user is { Role: UserRole.Doctor })
        {
            return DoctorsNotBuilt;
        }

        // The front desk and the admins have no listing that this consent is for.
        if (user is { Role: not UserRole.ClinicAdmin })
        {
            return SetConsentHandler.OtherRole;
        }

        if (user is null || await clinics.FindOwnAsync(cancellationToken) is not { } clinic)
        {
            return SetConsentHandler.NeverGiven;
        }

        var granted = (await consents.FindGrantedAsync(ConsentSubject.Staff, staffUserId, cancellationToken))
            .Where(consent => consent.Purpose == request.Purpose)
            .ToList();
        return request.Granted
            ? await GrantAsync(transaction, staffUserId, clinic, granted, request, cancellationToken)
            : await WithdrawAsync(transaction, staffUserId, clinic, granted, request.Purpose, cancellationToken);
    }

    /// <summary>Records the consent of a person who has just joined.</summary>
    internal async Task<Consent> AddAsync(
        ITransaction transaction, string staffUserId, string noticeVersion, Locale locale, CancellationToken cancellationToken)
    {
        var consent = new Consent(
            EntityId.New(), ConsentSubject.Staff, staffUserId, ConsentPurposes.StaffAccount, noticeVersion, locale, time.GetUtcNow().UtcDateTime);
        await consents.AddAsync(consent, cancellationToken);
        transaction.Audit(new AuditEntry("CONSENT_GRANTED", "consent", consent.Id, "purpose", "noticeVersion", "locale", "grantedAt"));
        return consent;
    }

    private async Task<Result<Consent>> GrantAsync(
        ITransaction transaction,
        string staffUserId,
        Clinic clinic,
        List<Consent> granted,
        SetConsent request,
        CancellationToken cancellationToken)
    {
        var same = granted.Find(consent => consent.NoticeVersion == request.NoticeVersion && consent.Locale == request.Locale);
        if (same is not null)
        {
            return same;
        }

        var added = await AddAsync(transaction, staffUserId, request.NoticeVersion, request.Locale!.Value, cancellationToken);
        var isReopened = clinic.Reopen();
        if (isReopened)
        {
            transaction.Audit(new AuditEntry("CLINIC_REOPENED", "clinic", clinic.Id, "status"));
        }

        // Also the first consent of the owner of a clinic that an admin created: from now on it can be approved.
        if (isReopened || (granted.Count == 0 && clinic.Status == ClinicStatus.Pending))
        {
            await PublishSubmittedAsync(transaction, clinic, cancellationToken);
        }

        // Every change of consent also writes the clinic. So a grant and a withdrawal at the same time collide, and one runs again.
        await clinics.SaveAsync(clinic, cancellationToken);
        return added;
    }

    // Every event writes to all admins, so an owner who gives and withdraws the consent all day must not flood them.
    private async Task PublishSubmittedAsync(ITransaction transaction, Clinic clinic, CancellationToken cancellationToken)
    {
        var limit = await sendLimits.GetSendLimitAsync(secrets.Hash(StaffSecrets.SubmittedClinic, clinic.Id), cancellationToken);
        if (limit.TrySend(time.GetUtcNow().UtcDateTime, out _))
        {
            await sendLimits.SaveSendLimitAsync(limit, cancellationToken);
            transaction.Publish(ClinicEvents.Submitted(clinic));
        }
    }

    private async Task<Result<Consent>> WithdrawAsync(
        ITransaction transaction,
        string staffUserId,
        Clinic clinic,
        List<Consent> granted,
        string purpose,
        CancellationToken cancellationToken)
    {
        if (granted.Count == 0)
        {
            var latest = await consents.FindLatestAsync(ConsentSubject.Staff, staffUserId, purpose, cancellationToken);
            return latest is null ? SetConsentHandler.NeverGiven : latest;
        }

        foreach (var consent in granted)
        {
            consent.Withdraw(time.GetUtcNow().UtcDateTime);
            await consents.SaveAsync(consent, cancellationToken);
            transaction.Audit(new AuditEntry("CONSENT_WITHDRAWN", "consent", consent.Id, "withdrawnAt"));
        }

        if (clinic.Close())
        {
            transaction.Audit(new AuditEntry("CLINIC_CLOSED", "clinic", clinic.Id, "status"));
        }

        await clinics.SaveAsync(clinic, cancellationToken);
        return granted.MaxBy(consent => consent.GrantedAt)!;
    }
}
