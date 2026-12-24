using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Schedules;

/// <summary>
/// Creates the sessions and slots that the weekly patterns of one doctor still need for the next 30 days. The
/// worker calls it again and again. When nothing is missing, it writes nothing.
/// </summary>
public sealed class FillScheduleHandler(IUnitOfWork unitOfWork, IScheduleRepository schedules, ScheduleChanges changes)
{
    /// <returns>The number of new sessions.</returns>
    public Task<Result<int>> HandleAsync(string doctorId, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync((transaction, cancel) => FillAsync(transaction, doctorId, cancel), cancellationToken);

    private async Task<Result<int>> FillAsync(ITransaction transaction, string doctorId, CancellationToken cancellationToken)
    {
        var schedule = await schedules.FindScheduleAsync(doctorId, cancellationToken);
        var missing = (await schedules.FindLinksAsync(doctorId, cancellationToken))
            .Where(link => link.CanPlan)
            .Select(link => (link.Link, Sessions: schedule.ToCreate(link.Link)))
            .Where(link => link.Sessions.Count > 0)
            .ToList();
        if (missing.Count == 0)
        {
            return 0;
        }

        // After the reads is early enough: they all see one moment, and a change since then makes the lock collide.
        await schedules.LockAsync(doctorId, cancellationToken);
        foreach (var (link, sessions) in missing)
        {
            await changes.CreateAsync(transaction, link, sessions, cancellationToken);
        }

        return missing.Sum(link => link.Sessions.Count);
    }
}
