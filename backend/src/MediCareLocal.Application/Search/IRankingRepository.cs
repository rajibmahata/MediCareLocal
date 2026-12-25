using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Search;

/// <summary>The stored ranking of all doctors. Needs a unit of work.</summary>
public interface IRankingRepository
{
    /// <summary>The average of all ratings of all doctors, which every score needs. 0 when there is no rating yet.</summary>
    Task<double> ReadPlatformAverageAsync(CancellationToken cancellationToken);

    /// <summary>Every doctor, also those who are not public yet.</summary>
    Task<IReadOnlyList<RankedDoctor>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Saves a new score for each of these doctors, by id.</summary>
    Task SaveAsync(IReadOnlyDictionary<string, double> scores, CancellationToken cancellationToken);
}

public sealed record RankedDoctor(string Id, DoctorRating Rating, double Score);
