using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <summary>
/// The consent <c>staff_account</c> of a doctor, or of the owner of a clinic. A withdrawal closes the doctor or
/// the clinic in the same transaction, so the listing ends at once. Giving it again sends it back to the admins.
/// </summary>
public sealed class StaffConsent(
    IConsentRepository consents,
    IStaffUserRepository staff,
    IClinicRepository clinics,
    IDoctorRepository doctors,
    ICertificateRepository certificates,
    IOtpRepository sendLimits,
    ISecrets secrets,
    TimeProvider time)
{
    internal async Task<Result<Consent>> SetAsync(
        ITransaction transaction, string staffUserId, SetConsent request, CancellationToken cancellationToken)
    {
        var user = await staff.FindAsync(staffUserId, cancellationToken);

        // The front desk and the admins have no listing that this consent is for.
        if (user is { Role: not (UserRole.ClinicAdmin or UserRole.Doctor) })
        {
            return SetConsentHandler.OtherRole;
        }

        if (user is null || await FindListingAsync(user.Role, cancellationToken) is not { } listing)
        {
            return SetConsentHandler.NeverGiven;
        }

        var granted = (await consents.FindGrantedAsync(ConsentSubject.Staff, staffUserId, cancellationToken))
            .Where(consent => consent.Purpose == request.Purpose)
            .ToList();
        return request.Granted
            ? await GrantAsync(transaction, staffUserId, listing, granted, request, cancellationToken)
            : await WithdrawAsync(transaction, staffUserId, listing, granted, request.Purpose, cancellationToken);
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

    private async Task<Listing?> FindListingAsync(UserRole role, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (role == UserRole.Doctor)
        {
            return await doctors.FindOwnAsync(cancellationToken) is { } doctor
                ? new Listing("DOCTOR", "doctor", doctor.Id, "verificationStatus", doctor.Close, () => doctor.Reopen(now), cancel => doctors.SaveAsync(doctor, cancel), Clinic: null)
                : null;
        }

        return await clinics.FindOwnAsync(cancellationToken) is { } clinic
            ? new Listing("CLINIC", "clinic", clinic.Id, "status", clinic.Close, () => clinic.Reopen(now), cancel => clinics.SaveAsync(clinic, cancel), clinic)
            : null;
    }

    private async Task<Result<Consent>> GrantAsync(
        ITransaction transaction,
        string staffUserId,
        Listing listing,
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
        var isReopened = listing.Reopen();
        if (isReopened)
        {
            transaction.Audit(listing.Changed("REOPENED"));
        }

        // Also the first consent of the owner of a clinic that an admin created: from now on it can be approved.
        if (listing.Clinic is { Status: ClinicStatus.Pending } clinic && (isReopened || granted.Count == 0))
        {
            await PublishSubmittedAsync(transaction, clinic, cancellationToken);
        }

        // Every change of consent also writes the listing. So a grant and a withdrawal at the same time collide, and one runs again.
        await listing.SaveAsync(cancellationToken);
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
        Listing listing,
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

        if (listing.Close())
        {
            transaction.Audit(listing.Changed("CLOSED"));
        }

        // Without the consent there is no reason to keep the certificate. The worker deletes it at its next run.
        if (listing.Clinic is null && await certificates.SetDeleteAfterAsync(listing.Id, time.GetUtcNow().UtcDateTime, cancellationToken))
        {
            transaction.Audit(new AuditEntry("CERTIFICATE_EXPIRED", "doctor", listing.Id, "deleteAfter"));
        }

        await listing.SaveAsync(cancellationToken);
        return granted.MaxBy(consent => consent.GrantedAt)!;
    }

    /// <summary>The clinic or the doctor that the public sees while there is a consent.</summary>
    private sealed record Listing(
        string Name,
        string EntityType,
        string Id,
        string StatusField,
        Func<bool> Close,
        Func<bool> Reopen,
        Func<CancellationToken, Task> SaveAsync,
        Clinic? Clinic)
    {
        public AuditEntry Changed(string how) => new($"{Name}_{how}", EntityType, Id, StatusField);
    }
}
