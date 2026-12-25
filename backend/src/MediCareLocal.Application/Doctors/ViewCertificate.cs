using System.Security.Cryptography;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>Opens the certificate for an admin. The audit record is saved first, so nobody sees a file without one.</summary>
public sealed class ViewCertificateHandler(
    IUnitOfWork unitOfWork, IDoctorRepository doctors, ICertificateRepository certificates, ICertificateStore store, TimeProvider time)
{
    public async Task<Result<byte[]>> HandleAsync(string doctorId, CancellationToken cancellationToken)
    {
        var recorded = await unitOfWork.RunAsync(
            (transaction, cancel) => RecordAsync(transaction, doctorId, cancel), cancellationToken);
        if (!recorded.IsSuccess)
        {
            return recorded.Error;
        }

        if (await store.ReadAsync(recorded.Value.StorageKey, cancellationToken) is not { } content)
        {
            return DoctorErrors.CertificateNotFound;
        }

        return Convert.ToHexStringLower(SHA256.HashData(content)) == recorded.Value.Sha256
            ? content
            : throw new InvalidOperationException("The file of a certificate is not the one that was uploaded.");
    }

    private async Task<Result<Certificate>> RecordAsync(
        ITransaction transaction, string doctorId, CancellationToken cancellationToken)
    {
        if (await doctors.FindAsync(doctorId, cancellationToken) is not { } doctor)
        {
            return DoctorErrors.NotFound;
        }

        if (await certificates.FindAsync(doctor.Id, cancellationToken) is not { } certificate
            || !certificate.IsThere(time.GetUtcNow().UtcDateTime))
        {
            return DoctorErrors.CertificateNotFound;
        }

        transaction.Audit(new AuditEntry("CERTIFICATE_VIEWED", "doctor", doctor.Id));
        return certificate;
    }
}
