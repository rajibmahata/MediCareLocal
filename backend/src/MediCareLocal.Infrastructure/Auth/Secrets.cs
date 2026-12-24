using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using MediCareLocal.Application.Auth;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Auth;

/// <summary>HMAC-SHA256 for hashes and AES-256-GCM for encryption. Each purpose has a key of its own, made from the one setting.</summary>
internal sealed class Secrets(IOptions<FieldOptions> options) : ISecrets
{
    private const int KeyBytes = 32;
    private const int NonceBytes = 12;
    private const int TagBytes = 16;

    private readonly ConcurrentDictionary<string, byte[]> _keys = new();

    public string Hash(string purpose, string value) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Key($"hash:{purpose}"), Encoding.UTF8.GetBytes(value)));

    public bool HashMatches(string purpose, string value, string hash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(purpose, value)), Encoding.ASCII.GetBytes(hash));

    public string Encrypt(string purpose, string value) =>
        Convert.ToBase64String(EncryptBytes(purpose, Encoding.UTF8.GetBytes(value)));

    public string Decrypt(string purpose, string encrypted) =>
        Encoding.UTF8.GetString(DecryptBytes(purpose, Convert.FromBase64String(encrypted)));

    public byte[] EncryptBytes(string purpose, ReadOnlySpan<byte> value)
    {
        var result = new byte[NonceBytes + TagBytes + value.Length];
        var nonce = result.AsSpan(0, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(Key($"encrypt:{purpose}"), TagBytes);
        aes.Encrypt(nonce, value, result.AsSpan(NonceBytes + TagBytes), result.AsSpan(NonceBytes, TagBytes));
        return result;
    }

    public byte[] DecryptBytes(string purpose, ReadOnlySpan<byte> encrypted)
    {
        var value = new byte[encrypted.Length - NonceBytes - TagBytes];
        using var aes = new AesGcm(Key($"encrypt:{purpose}"), TagBytes);
        aes.Decrypt(encrypted[..NonceBytes], encrypted[(NonceBytes + TagBytes)..], encrypted.Slice(NonceBytes, TagBytes), value);
        return value;
    }

    private byte[] Key(string use) => _keys.GetOrAdd(use, name => HKDF.DeriveKey(
        HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(options.Value.EncryptionKey), KeyBytes, info: Encoding.UTF8.GetBytes(name)));
}
