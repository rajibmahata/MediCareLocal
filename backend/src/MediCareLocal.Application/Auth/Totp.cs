using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MediCareLocal.Application.Auth;

/// <summary>Codes of an authenticator app: RFC 6238 with six digits, 30 seconds and SHA-1, which every app knows.</summary>
public static class Totp
{
    private const int SecretBytes = 20;
    private const int StepSeconds = 30;
    private const int Codes = 1_000_000;
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>A new secret in base32, as authenticator apps take it.</summary>
    public static string NewSecret()
    {
        var text = new StringBuilder();
        var (buffer, bits) = (0, 0);
        foreach (var value in RandomNumberGenerator.GetBytes(SecretBytes))
        {
            buffer = (buffer << 8) | value;
            for (bits += 8; bits >= 5; bits -= 5)
            {
                text.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
            }

            buffer &= (1 << bits) - 1;
        }

        return text.ToString();
    }

    /// <summary>The address behind the QR code.</summary>
    public static string Uri(string secret, string productName, string email)
    {
        var issuer = System.Uri.EscapeDataString(productName);
        return $"otpauth://totp/{issuer}:{System.Uri.EscapeDataString(email)}?secret={secret}&issuer={issuer}";
    }

    public static string Code(string secret, DateTime at) => Code(FromBase32(secret), StepOf(at));

    /// <summary>
    /// The time step of the code, or nothing when it is wrong. The step before and after now count
    /// too, because the clock of a phone is never exact.
    /// </summary>
    /// <param name="secret">In base32.</param>
    /// <param name="code">Six digits.</param>
    /// <param name="now">The time of the server.</param>
    /// <param name="after">The step of the last code that was used. Only newer ones count.</param>
    public static long? Match(string secret, string code, DateTime now, long after)
    {
        var key = FromBase32(secret);
        long? match = null;
        for (var step = StepOf(now) - 1; step <= StepOf(now) + 1; step++)
        {
            var isRight = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Code(key, step)), Encoding.UTF8.GetBytes(code));
            if (isRight && step > after)
            {
                match = step;
            }
        }

        return match;
    }

    private static long StepOf(DateTime time) => new DateTimeOffset(time, TimeSpan.Zero).ToUnixTimeSeconds() / StepSeconds;

    [SuppressMessage("Security", "CA5350", Justification = "Many authenticator apps know only SHA-1. HMAC is safe with it.")]
    private static string Code(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(key, counter);
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(hash[^1] & 15)) & int.MaxValue;
        return (number % Codes).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] FromBase32(string text)
    {
        var bytes = new List<byte>();
        var (buffer, bits) = (0, 0);
        foreach (var letter in text)
        {
            buffer = (buffer << 5) | Alphabet.IndexOf(letter, StringComparison.Ordinal);
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }

        return [.. bytes];
    }
}
