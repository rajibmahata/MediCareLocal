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

    public string Encrypt(string purpose, string value)
    {
        var text = Encoding.UTF8.GetBytes(value);
        var result = new byte[NonceBytes + TagBytes + text.Length];
        var nonce = result.AsSpan(0, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(Key($"encrypt:{purpose}"), TagBytes);
        aes.Encrypt(nonce, text, result.AsSpan(NonceBytes + TagBytes), result.AsSpan(NonceBytes, TagBytes));
        return Convert.ToBase64String(result);
    }

    public string Decrypt(string purpose, string encrypted)
    {
        var bytes = Convert.FromBase64String(encrypted);
        var text = new byte[bytes.Length - NonceBytes - TagBytes];
        using var aes = new AesGcm(Key($"encrypt:{purpose}"), TagBytes);
        aes.Decrypt(bytes.AsSpan(0, NonceBytes), bytes.AsSpan(NonceBytes + TagBytes), bytes.AsSpan(NonceBytes, TagBytes), text);
        return Encoding.UTF8.GetString(text);
    }

    private byte[] Key(string use) => _keys.GetOrAdd(use, name => HKDF.DeriveKey(
        HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(options.Value.EncryptionKey), KeyBytes, info: Encoding.UTF8.GetBytes(name)));
}
