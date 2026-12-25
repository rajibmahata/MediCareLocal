using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Everything here takes part in the transaction of the unit of work.</summary>
public interface IOtpRepository
{
    /// <summary>The codes sent to this phone, or an empty limit.</summary>
    Task<OtpSendLimit> GetSendLimitAsync(string phoneHash, CancellationToken cancellationToken);

    /// <summary>The same for a limit with other numbers. The hash needs a purpose of its own.</summary>
    Task<OtpSendLimit> GetSendLimitAsync(string hash, int most, TimeSpan window, CancellationToken cancellationToken);

    Task SaveSendLimitAsync(OtpSendLimit limit, CancellationToken cancellationToken);

    Task AddAsync(OtpChallenge challenge, CancellationToken cancellationToken);

    Task<OtpChallenge?> FindAsync(string challengeId, CancellationToken cancellationToken);

    Task SaveAsync(OtpChallenge challenge, CancellationToken cancellationToken);
}
