using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Everything here takes part in the transaction of the unit of work.</summary>
public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshToken token, CancellationToken cancellationToken);

    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Two uses at the same moment collide here, so the second one runs again and sees the first.</summary>
    Task MarkUsedAsync(string id, CancellationToken cancellationToken);

    /// <summary>Ends one session.</summary>
    /// <returns>Whether there was anything left to end.</returns>
    Task<bool> EndFamilyAsync(string familyId, CancellationToken cancellationToken);

    /// <summary>Ends every session of this person, on every device.</summary>
    /// <returns>Whether there was anything left to end.</returns>
    Task<bool> EndAllAsync(UserType userType, string userId, CancellationToken cancellationToken);
}
