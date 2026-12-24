using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Doctors;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Certificates;

public sealed class CertificateOptions
{
    public const string Section = "Certificates";

    /// <summary>A folder that no web server serves. The API and the worker share it.</summary>
    public string Path { get; set; } = "";

    /// <summary>How often the worker looks for certificates to delete.</summary>
    public TimeSpan CleanEvery { get; set; } = TimeSpan.FromHours(1);
}

/// <summary>One file for each certificate, encrypted with the key of the server.</summary>
internal sealed class CertificateStore(ISecrets secrets, IOptions<CertificateOptions> options) : ICertificateStore
{
    private const string Purpose = "certificate";

    public async Task SaveAsync(string storageKey, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        var path = PathOf(storageKey);
        Directory.CreateDirectory(options.Value.Path);
        await File.WriteAllBytesAsync(path, secrets.EncryptBytes(Purpose, content.Span), cancellationToken);
    }

    public async Task<byte[]?> ReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            return secrets.DecryptBytes(Purpose, await File.ReadAllBytesAsync(PathOf(storageKey), cancellationToken));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Delete(string storageKey)
    {
        try
        {
            File.Delete(PathOf(storageKey));
        }
        catch (DirectoryNotFoundException)
        {
            // Nothing was ever saved.
        }
    }

    public IEnumerable<string> ListSavedBefore(DateTime time) =>
        Directory.Exists(options.Value.Path)
            ? new DirectoryInfo(options.Value.Path).EnumerateFiles()
                .Where(file => IsKey(file.Name) && file.LastWriteTimeUtc < time)
                .Select(file => file.Name)
            : [];

    private string PathOf(string storageKey) => IsKey(storageKey)
        ? Path.Combine(options.Value.Path, storageKey)
        : throw new ArgumentException("This is not a storage key.", nameof(storageKey));

    // Only names that we made. So a key can never point to another folder, and other files are never deleted.
    private static bool IsKey(string name) => name.Length == 32 && name.All(char.IsAsciiHexDigitLower);
}
