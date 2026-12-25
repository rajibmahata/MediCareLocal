using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>
/// The records of the certificates, at most one for each doctor. A record names no clinic, so find the doctor
/// through <see cref="IDoctorRepository"/> first. Methods with Read need no transaction.
/// </summary>
public interface ICertificateRepository
{
    Task<Certificate?> FindAsync(string doctorId, CancellationToken cancellationToken);

    Task<Certificate?> ReadAsync(string doctorId, CancellationToken cancellationToken);

    /// <summary>Saves the certificate instead of the one that was there.</summary>
    /// <returns>The old one, whose file has no use any more.</returns>
    Task<Certificate?> ReplaceAsync(Certificate certificate, CancellationToken cancellationToken);

    /// <summary>
    /// Returns false when this doctor has no certificate, or when its time is over already. So a later decision never
    /// brings back a file that nobody may open any more.
    /// </summary>
    Task<bool> SetDeleteAfterAsync(string doctorId, DateTime deleteAfter, CancellationToken cancellationToken);

    /// <summary>Removes some records that are due, and returns them.</summary>
    Task<IReadOnlyList<Certificate>> RemoveDueAsync(DateTime now, CancellationToken cancellationToken);

    /// <summary>Those of the storage keys that a record names.</summary>
    Task<IReadOnlySet<string>> ReadKnownKeysAsync(IReadOnlyCollection<string> storageKeys, CancellationToken cancellationToken);
}

/// <summary>
/// The files of the certificates, encrypted and outside the web root. It is not part of a transaction: save a file
/// before its record, and delete it after its record. What a crash leaves behind has no record, and the worker
/// removes it.
/// </summary>
public interface ICertificateStore
{
    Task SaveAsync(string storageKey, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Nothing when there is no such file.</summary>
    Task<byte[]?> ReadAsync(string storageKey, CancellationToken cancellationToken);

    /// <summary>Does nothing when there is no such file.</summary>
    void Delete(string storageKey);

    /// <summary>The storage keys of the files that were saved before this time.</summary>
    IEnumerable<string> ListSavedBefore(DateTime time);
}
