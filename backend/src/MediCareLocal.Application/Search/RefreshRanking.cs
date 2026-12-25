using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Search;

/// <summary>
/// Calculates the ranking score of every doctor again (BR-9). A review changes the average of the platform, which
/// is a part of all scores. A new doctor gets the first score here too. Safe to run twice, and on two workers at once.
/// </summary>
public sealed class RefreshRankingHandler(IUnitOfWork unitOfWork, IRankingRepository ranking)
{
    // A smaller change is only the inexact arithmetic of a computer.
    private const double SmallestChange = 1e-9;

    // Other changes of a doctor, such as a new schedule, wait for this transaction. So it stays short.
    private const int MostAtOnce = 500;

    /// <returns>How many scores have changed.</returns>
    public async Task<int> HandleAsync(CancellationToken cancellationToken)
    {
        var total = 0;
        int changed;
        do
        {
            changed = (await unitOfWork.RunAsync(RefreshAsync, cancellationToken)).Value;
            total += changed;
        }
        while (changed == MostAtOnce);

        return total;
    }

    private async Task<Result<int>> RefreshAsync(ITransaction transaction, CancellationToken cancellationToken)
    {
        var doctors = await ranking.ListAsync(cancellationToken);
        var platformAverage = await ranking.ReadPlatformAverageAsync(cancellationToken);
        var changed = doctors
            .Select(doctor => (doctor.Id, Old: doctor.Score, New: doctor.Rating.Score(platformAverage)))
            .Where(score => Math.Abs(score.Old - score.New) > SmallestChange)
            .Take(MostAtOnce)
            .ToDictionary(score => score.Id, score => score.New);
        if (changed.Count > 0)
        {
            await ranking.SaveAsync(changed, cancellationToken);

            // One record for all of them. A score follows from the ratings, and nobody decides it.
            transaction.Audit(new AuditEntry("RANKING_UPDATED", "ranking", "ranking.allDoctors", "rankScore"));
        }

        return changed.Count;
    }
}
