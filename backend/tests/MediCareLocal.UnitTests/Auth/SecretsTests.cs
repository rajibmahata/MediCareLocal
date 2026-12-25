using MediCareLocal.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace MediCareLocal.UnitTests.Auth;

public sealed class SecretsTests
{
    private const string Value = "+919876543210";

    private readonly Secrets _secrets = With("a-key-that-only-this-test-uses-123");

    [Fact]
    public void Encrypt_CanBeReadBackAndLooksDifferentEachTime()
    {
        var first = _secrets.Encrypt("phone", Value);
        var second = _secrets.Encrypt("phone", Value);

        Assert.NotEqual(first, second);
        Assert.Equal(Value, _secrets.Decrypt("phone", first));
        Assert.Equal(Value, _secrets.Decrypt("phone", second));
    }

    [Fact]
    public void Decrypt_WithAnotherKeyOrPurposeOrChangedText_Throws()
    {
        var encrypted = _secrets.Encrypt("phone", Value);
        var bytes = Convert.FromBase64String(encrypted);
        bytes[^1] ^= 1;

        Assert.ThrowsAny<Exception>(() => With("another-key-that-only-this-test-uses").Decrypt("phone", encrypted));
        Assert.ThrowsAny<Exception>(() => _secrets.Decrypt("totp", encrypted));
        Assert.ThrowsAny<Exception>(() => _secrets.Decrypt("phone", Convert.ToBase64String(bytes)));
    }

    [Fact]
    public void EncryptBytes_CanBeReadBackAndHidesTheContent()
    {
        var content = Enumerable.Repeat((byte)'a', 1000).ToArray();

        var encrypted = _secrets.EncryptBytes("certificate", content);

        Assert.Equal(content, _secrets.DecryptBytes("certificate", encrypted));
        Assert.Equal(-1, encrypted.AsSpan().IndexOf("aaaaaaaa"u8));
        Assert.ThrowsAny<Exception>(() => _secrets.DecryptBytes("totp", encrypted));
    }

    [Fact]
    public void Hash_DependsOnValuePurposeAndKey()
    {
        var hash = _secrets.Hash("code", "123456");

        Assert.True(_secrets.HashMatches("code", "123456", hash));
        Assert.False(_secrets.HashMatches("code", "123457", hash));
        Assert.False(_secrets.HashMatches("phone", "123456", hash));
        Assert.False(With("another-key-that-only-this-test-uses").HashMatches("code", "123456", hash));
    }

    private static Secrets With(string key) => new(Options.Create(new FieldOptions { EncryptionKey = key }));
}
