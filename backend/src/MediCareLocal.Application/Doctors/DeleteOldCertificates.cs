using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>
/// Deletes the certificates whose time is over, and files without a record, which a crash can leave behind.
/// Safe to run twice, and on two workers at once.
/// </summary>
public sealed class DeleteOldCertificatesHandler(
    IUnitOfWork unitOfWork, ICertificateRepository certificates, ICertificateStore store, TimeProvider time)
{
    // The file of an upload that is still running has no record yet. No upload takes this long.
    private static readonly TimeSpan UploadIsOver = TimeSpan.FromHours(1);

    private const int KeysAtOnce = 500;

    /// <returns>How many files were deleted.</returns>
    public async Task<int> HandleAsync(CancellationToken cancellationToken)
    {
        var deleted = 0;
        IReadOnlyList<Certificate> due;
        do
        {
            // The records first. If the worker stops in between, the files have no record and are found below.
            due = (await unitOfWork.RunAsync(RemoveDueAsync, cancellationToken)).Value;
            foreach (var certificate in due)
            {
                store.Delete(certificate.StorageKey);
                deleted++;
            }
        }
        while (due.Count > 0);

        var before = time.GetUtcNow().UtcDateTime - UploadIsOver;
        foreach (var keys in store.ListSavedBefore(before).Chunk(KeysAtOnce))
        {
            var known = await certificates.ReadKnownKeysAsync(keys, cancellationToken);
            foreach (var key in keys.Where(key => !known.Contains(key)))
            {
                store.Delete(key);
                deleted++;
            }
        }

        return deleted;
    }

    private async Task<Result<IReadOnlyList<Certificate>>> RemoveDueAsync(ITransaction transaction, CancellationToken cancellationToken)
    {
        var due = await certificates.RemoveDueAsync(time.GetUtcNow().UtcDateTime, cancellationToken);
        foreach (var certificate in due)
        {
            transaction.Audit(new AuditEntry("CERTIFICATE_DELETED", "doctor", certificate.DoctorId, "certificate"));
        }

        return Result.Success(due);
    }
}
