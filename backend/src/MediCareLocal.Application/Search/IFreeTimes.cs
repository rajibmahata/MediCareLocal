namespace MediCareLocal.Application.Search;

/// <summary>Reads the times that a person can book now. It does not check who is public.</summary>
public interface IFreeTimes
{
    /// <summary>The next free time of each doctor at each clinic. Without one, or without an active link, there is no entry.</summary>
    /// <param name="places">Which doctors at which clinics.</param>
    /// <param name="now">Times that have started are not free.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<IReadOnlyDictionary<Workplace, DateTime>> NextAsync(
        IReadOnlyCollection<Workplace> places, DateTime now, CancellationToken cancellationToken);

    /// <summary>The free times that start in this period, in order.</summary>
    /// <param name="place">The doctor and the clinic.</param>
    /// <param name="now">Times that have started are not free.</param>
    /// <param name="from">The start of the period.</param>
    /// <param name="before">The end of the period. A time that starts then is not in it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<IReadOnlyList<FreeSlot>> ListAsync(
        Workplace place, DateTime now, DateTime from, DateTime before, CancellationToken cancellationToken);
}

/// <summary>A doctor at a clinic.</summary>
public sealed record Workplace(string ClinicId, string DoctorId);

/// <param name="Id">Of the slot.</param>
/// <param name="StartAt">In UTC.</param>
/// <param name="EndAt">In UTC.</param>
public sealed record FreeSlot(string Id, DateTime StartAt, DateTime EndAt);
