using MediCareLocal.Domain.Settings;

namespace MediCareLocal.Application.Settings;

/// <summary>The settings for the features that follow them. Ask each time, so that a change counts at once.</summary>
public interface ISettings
{
    Task<PlatformSettings> ReadAsync(CancellationToken cancellationToken);
}

/// <summary>For the change of an admin. Everything here takes part in the transaction of the unit of work.</summary>
public interface ISettingsRepository
{
    Task<PlatformSettings> FindAsync(CancellationToken cancellationToken);

    /// <summary>Saves the settings that are different, and leaves the others alone.</summary>
    /// <returns>The keys of what was saved, such as <c>booking.holdMinutes</c>.</returns>
    Task<IReadOnlyList<string>> SaveAsync(
        PlatformSettings before, PlatformSettings after, string updatedBy, CancellationToken cancellationToken);
}
