using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using MediCareLocal.Application.Auth;
using Microsoft.Extensions.Logging;

namespace MediCareLocal.Infrastructure.Auth;

/// <summary>
/// Asks Pwned Passwords, a free public list. Only the first 5 characters of a hash leave the
/// server. Hundreds of passwords share them, and the comparison happens here.
/// </summary>
internal sealed partial class LeakedPasswords(HttpClient client, ILogger<LeakedPasswords> logger) : ILeakedPasswords
{
    private const int PrefixLength = 5;

    /// <summary>A person waits for the answer.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public static HttpClient NewClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            BaseAddress = new Uri("https://api.pwnedpasswords.com/"),
            Timeout = Timeout,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("password-check");

        // Fills every answer up to a similar size, so its length tells nothing.
        client.DefaultRequestHeaders.Add("Add-Padding", "true");
        return client;
    }

    public async Task<bool> ContainsAsync(string password, CancellationToken cancellationToken)
    {
        var hash = Hash(password);
        try
        {
            var lines = await client.GetStringAsync(new Uri($"range/{hash[..PrefixLength]}", UriKind.Relative), cancellationToken);

            // Each line is the rest of a hash and how often it was found. Padding has the count 0.
            return lines.Split('\n', StringSplitOptions.TrimEntries)
                .Any(line => line.StartsWith($"{hash[PrefixLength..]}:", StringComparison.OrdinalIgnoreCase)
                    && !line.EndsWith(":0", StringComparison.Ordinal));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogNotChecked(e);
            return false;
        }
    }

    [SuppressMessage("Security", "CA5350", Justification = "The list is made with SHA-1. This is a search key, and the password is stored with PBKDF2.")]
    private static string Hash(string password) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));

    [LoggerMessage(Level = LogLevel.Warning, Message = "The list of leaked passwords did not answer, so a new password was accepted without this check")]
    private partial void LogNotChecked(Exception exception);
}
