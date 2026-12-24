namespace MediCareLocal.Application.Auth;

/// <summary>
/// Protects values with the key of the server, so a copy of the database is not enough to read them.
/// The purpose keeps the values of one field from working in another.
/// </summary>
public interface ISecrets
{
    /// <summary>
    /// A hash that needs the key. A plain hash of a phone or of six digits is found by trying them all.
    /// </summary>
    string Hash(string purpose, string value);

    bool HashMatches(string purpose, string value, string hash);

    string Encrypt(string purpose, string value);

    string Decrypt(string purpose, string encrypted);

    byte[] EncryptBytes(string purpose, ReadOnlySpan<byte> value);

    byte[] DecryptBytes(string purpose, ReadOnlySpan<byte> encrypted);
}
