using System.Linq.Expressions;
using MediCareLocal.Application.Admin;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Certificates;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Privacy;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Admin;

/// <summary>Reads the collections of clinics and doctors side by side. Only for endpoints with an admin policy.</summary>
internal sealed class WaitingApprovals(IMongoDatabase database, TimeProvider time) : IWaitingApprovals
{
    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);
    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);
    private readonly IMongoCollection<StaffUserDocument> _staff = database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection);
    private readonly IMongoCollection<ConsentDocument> _consents = database.GetCollection<ConsentDocument>(ConsentDocument.Collection);

    private readonly IMongoCollection<CertificateDocument> _certificates =
        database.GetCollection<CertificateDocument>(CertificateDocument.Collection);

    public async Task<IReadOnlyList<WaitingApproval>> ReadAsync(QueuePosition? after, int limit, CancellationToken cancellationToken)
    {
        // Each list alone can fill the page, so both are read up to the limit.
        var clinics = await _clinics
            .Find(Waiting<ClinicDocument>(clinic => clinic.Status == ClinicStatus.Pending, clinic => clinic.SubmittedAt, clinic => clinic.Id, after))
            .SortBy(clinic => clinic.SubmittedAt).ThenBy(clinic => clinic.Id)
            .Limit(limit)
            .Project(clinic => new { clinic.Id, clinic.Name, clinic.Email, clinic.SubmittedAt, clinic.CreatedAt, clinic.PinDistanceKm })
            .ToListAsync(cancellationToken);
        var doctors = await _doctors
            .Find(Waiting<DoctorDocument>(
                doctor => doctor.VerificationStatus == VerificationStatus.Pending, doctor => doctor.SubmittedAt, doctor => doctor.Id, after))
            .SortBy(doctor => doctor.SubmittedAt).ThenBy(doctor => doctor.Id)
            .Limit(limit)
            .Project(doctor => new { doctor.Id, doctor.Name, doctor.SubmittedAt, doctor.CreatedAt })
            .ToListAsync(cancellationToken);

        var confirmedClinics = await ConfirmedClinicsAsync([.. clinics.Select(clinic => clinic.Email)], cancellationToken);
        var doctorIds = doctors.Select(doctor => doctor.Id).ToList();
        var confirmedDoctors = await ConfirmedDoctorsAsync(doctorIds, cancellationToken);
        var withCertificate = await WithCertificateAsync(doctorIds, cancellationToken);
        return
        [
            .. clinics
                .Select(clinic => new WaitingApproval(
                    ApprovalType.Clinic,
                    clinic.Id.ToString(),
                    clinic.Name,
                    clinic.SubmittedAt ?? clinic.CreatedAt,
                    clinic.PinDistanceKm,
                    confirmedClinics.Contains((clinic.Email, clinic.Id)),
                    HasCertificate: false))
                .Concat(doctors.Select(doctor => new WaitingApproval(
                    ApprovalType.Doctor,
                    doctor.Id.ToString(),
                    doctor.Name,
                    doctor.SubmittedAt ?? doctor.CreatedAt,
                    PinDistanceKm: null,
                    confirmedDoctors.Contains(doctor.Id),
                    withCertificate.Contains(doctor.Id))))
                .OrderBy(waiting => waiting.SubmittedAt)
                .ThenBy(waiting => waiting.Id, StringComparer.Ordinal)
                .Take(limit),
        ];
    }

    public async Task<bool> IsConfirmedAsync(Clinic clinic, CancellationToken cancellationToken) =>
        (await ConfirmedClinicsAsync([clinic.Email], cancellationToken)).Contains((clinic.Email, ObjectId.Parse(clinic.Id)));

    private static FilterDefinition<T> Waiting<T>(
        Expression<Func<T, bool>> isPending, Expression<Func<T, DateTime?>> submittedAt, Expression<Func<T, ObjectId>> id, QueuePosition? after)
    {
        var filter = Builders<T>.Filter;
        return after is null
            ? filter.Where(isPending)
            : filter.And(
                filter.Where(isPending),
                filter.Or(
                    filter.Gt(submittedAt, after.SubmittedAt),
                    filter.And(filter.Eq(submittedAt, after.SubmittedAt), filter.Gt(id, ObjectId.Parse(after.Id)))));
    }

    /// <summary>The same rule as in the decision: the login with the email of the clinic, if it belongs to that clinic.</summary>
    private async Task<HashSet<(string Email, ObjectId ClinicId)>> ConfirmedClinicsAsync(
        List<string> emails, CancellationToken cancellationToken)
    {
        var owners = await _staff
            .Find(user => emails.Contains(user.Email) && user.PasswordHash != null && user.ClinicId != null)
            .Limit(emails.Count + 1)
            .Project(user => new { user.Id, user.Email, user.ClinicId })
            .ToListAsync(cancellationToken);
        var agreed = await WithConsentAsync([.. owners.Select(owner => owner.Id)], cancellationToken);
        return [.. owners.Where(owner => agreed.Contains(owner.Id)).Select(owner => (owner.Email, owner.ClinicId!.Value))];
    }

    private async Task<HashSet<ObjectId>> ConfirmedDoctorsAsync(List<ObjectId> doctorIds, CancellationToken cancellationToken)
    {
        var ids = doctorIds.Select(id => (ObjectId?)id).ToList();
        var logins = await _staff
            .Find(user => ids.Contains(user.DoctorId) && user.PasswordHash != null)
            .Limit(ids.Count + 1)
            .Project(user => new { user.Id, user.DoctorId })
            .ToListAsync(cancellationToken);
        var agreed = await WithConsentAsync([.. logins.Select(login => login.Id)], cancellationToken);
        return [.. logins.Where(login => agreed.Contains(login.Id)).Select(login => login.DoctorId!.Value)];
    }

    private async Task<HashSet<ObjectId>> WithConsentAsync(List<ObjectId> staffIds, CancellationToken cancellationToken)
    {
        // A person can have one for each version and language of the notice, so this asks for the people and not for the records.
        using var agreed = await _consents.DistinctAsync(
            consent => consent.SubjectId,
            consent => staffIds.Contains(consent.SubjectId)
                && consent.SubjectType == ConsentSubject.Staff
                && consent.Purpose == ConsentPurposes.StaffAccount
                && consent.WithdrawnAt == null,
            cancellationToken: cancellationToken);
        return [.. await agreed.ToListAsync(cancellationToken)];
    }

    private async Task<HashSet<ObjectId>> WithCertificateAsync(List<ObjectId> doctorIds, CancellationToken cancellationToken)
    {
        // As Certificate.IsThere.
        var now = time.GetUtcNow().UtcDateTime;
        var found = await _certificates
            .Find(certificate => doctorIds.Contains(certificate.DoctorId) && (certificate.DeleteAfter == null || certificate.DeleteAfter > now))
            .Limit(doctorIds.Count + 1)
            .Project(certificate => certificate.DoctorId)
            .ToListAsync(cancellationToken);
        return [.. found];
    }
}
