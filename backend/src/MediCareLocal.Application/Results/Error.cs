namespace MediCareLocal.Application.Results;

/// <summary>
/// An expected failure. The message is for developers: people see a translated text that the
/// frontend picks by code. Never put personal data in it.
/// </summary>
public sealed record Error(ErrorCode Code, string Message)
{
    /// <summary>Field name, as in the request, and what is wrong with it.</summary>
    public IReadOnlyDictionary<string, string>? Fields { get; init; }

    /// <summary>When the caller may try again. Belongs to <see cref="ErrorCode.RateLimited"/>.</summary>
    public TimeSpan? RetryAfter { get; init; }
}
