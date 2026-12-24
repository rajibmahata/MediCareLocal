using MediCareLocal.Application.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure.Auth;

/// <summary>PBKDF2 with SHA-512 and a random salt.</summary>
internal sealed class Passwords : IPasswords
{
    // The number of OWASP for SHA-512. The default of the library is lower.
    private const int Iterations = 210_000;
    private static readonly object NoUser = new();

    private readonly PasswordHasher<object> _hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = Iterations }));
    private readonly Lazy<string> _hashOfNobody;

    public Passwords() => _hashOfNobody = new(() => Hash(Guid.NewGuid().ToString()));

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Matches(string password, string? hash) =>
        _hasher.VerifyHashedPassword(NoUser, hash ?? _hashOfNobody.Value, password) != PasswordVerificationResult.Failed && hash is not null;
}
