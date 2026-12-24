using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Everything here takes part in the transaction of the unit of work.</summary>
public interface IOtpRepository
{
    /// <summary>The codes sent to this phone, or an empty limit.</summary>
    Task<OtpSendLimit> GetSendLimitAsync(string phoneHash, CancellationToken cancellationToken);

    Task SaveSendLimitAsync(OtpSendLimit limit, CancellationToken cancellationToken);

    Task AddAsync(OtpChallenge challenge, CancellationToken cancellationToken);

    Task<OtpChallenge?> FindAsync(string challengeId, CancellationToken cancellationToken);

    Task SaveAsync(OtpChallenge challenge, CancellationToken cancellationToken);
}
