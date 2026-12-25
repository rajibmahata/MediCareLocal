using System.Security.Cryptography;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>
/// A clinic uploads the certificate of a doctor who works there. The name of the file is not used at all.
/// </summary>
public sealed class UploadCertificateHandler(
    IUnitOfWork unitOfWork,
    IClinicRepository clinics,
    IDoctorRepository doctors,
    ICertificateRepository certificates,
    ICertificateStore store,
    TimeProvider time)
{
    public async Task<Result> HandleAsync(string doctorId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        if (content.Length > CertificateFile.LargestBytes || CertificateFile.TypeOf(content.Span) is not { } contentType)
        {
            return DoctorErrors.FileNotAccepted;
        }

        var certificate = new Certificate(
            EntityId.New(),
            doctorId,
            StorageKey: Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
            contentType,
            Convert.ToHexStringLower(SHA256.HashData(content.Span)),
            time.GetUtcNow().UtcDateTime,
            DeleteAfter: null);

        // After an exception nobody knows if the record was saved, so the file stays and the worker looks later.
        await store.SaveAsync(certificate.StorageKey, content, cancellationToken);
        var result = await unitOfWork.RunAsync(
            (transaction, cancel) => SaveAsync(transaction, certificate, cancel), cancellationToken);
        if (!result.IsSuccess)
        {
            store.Delete(certificate.StorageKey);
            return result.Error;
        }

        if (result.Value is { } replaced)
        {
            store.Delete(replaced.StorageKey);
        }

        return Result.Success();
    }

    private async Task<Result<Certificate?>> SaveAsync(
        ITransaction transaction, Certificate certificate, CancellationToken cancellationToken)
    {
        if (await doctors.FindAsync(certificate.DoctorId, cancellationToken) is not { } doctor)
        {
            return DoctorErrors.NotFound;
        }

        // Another clinic may have uploaded a good one, and a suspended clinic must not replace it.
        if (await clinics.FindOwnAsync(cancellationToken) is not { Status: ClinicStatus.Active })
        {
            return ClinicErrors.NotActive;
        }

        var wasRejected = doctor.Status == VerificationStatus.Rejected;
        if (!doctor.ReceiveCertificate(certificate.UploadedAt))
        {
            return DoctorErrors.WrongStatus;
        }

        // Also when the status stays. So a decision at the same time collides with the new certificate.
        await doctors.SaveAsync(doctor, cancellationToken);
        var replaced = await certificates.ReplaceAsync(certificate, cancellationToken);
        transaction.Audit(new AuditEntry(
            "CERTIFICATE_UPLOADED", "doctor", doctor.Id, wasRejected ? ["certificate", "verificationStatus", "verificationReason"] : ["certificate"]));
        return Result.Success(replaced);
    }
}
