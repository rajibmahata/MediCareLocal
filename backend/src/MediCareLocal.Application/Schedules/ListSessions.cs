using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Schedules;

/// <summary>The sessions of the clinic or the doctor who calls, also the cancelled ones.</summary>
public sealed class ListSessionsHandler(IScheduleRepository schedules)
{
    private const int MostDays = 62;

    private static readonly DateOnly Earliest = new(2020, 1, 1);
    private static readonly DateOnly Latest = new(2999, 12, 31);

    /// <param name="from">The first date, in India.</param>
    /// <param name="to">The last date, in India. It counts too.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<Result<IReadOnlyList<PlannedSession>>> HandleAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (from < Earliest || from > Latest)
        {
            return ScheduleErrors.Invalid("from", "A date from 2020 on.");
        }

        return to < from || to.DayNumber - from.DayNumber >= MostDays
            ? ScheduleErrors.Invalid("to", $"Not before from, and up to {MostDays} days in all.")
            : Result.Success(await schedules.ReadSessionsAsync(from, to, cancellationToken));
    }
}
