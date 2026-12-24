using System.Diagnostics;
using MediCareLocal.Application.Schedules;

namespace MediCareLocal.Worker;

/// <summary>
/// Keeps the sessions and slots of the weekly patterns 30 days ahead. It looks often, so that a new day in India
/// and a doctor or clinic that is allowed again get their slots soon. Two workers at the same time do no harm.
/// </summary>
public sealed partial class ScheduleFiller(IServiceScopeFactory scopes, TimeProvider time, ILogger<ScheduleFiller> logger)
    : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, time);
        do
        {
            await FillAllAsync(stoppingToken);
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    /// <summary>One round over all doctors who have a weekly pattern.</summary>
    public async Task FillAllAsync(CancellationToken stoppingToken)
    {
        IReadOnlyList<string> doctors;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            doctors = await scope.ServiceProvider.GetRequiredService<IScheduleRepository>().ReadDoctorsWithPatternAsync(stoppingToken);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogListFailed(e);
            return;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        foreach (var doctorId in doctors)
        {
            if (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            await FillAsync(doctorId, stoppingToken);
        }
    }

    // One doctor who fails does not keep the others waiting.
    private async Task FillAsync(string doctorId, CancellationToken stoppingToken)
    {
        // The logs and the audit records of this doctor get the same trace id.
        using var activity = new Activity("FillSchedule").Start();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<FillScheduleHandler>().HandleAsync(doctorId, stoppingToken);
            if (result.IsSuccess && result.Value > 0)
            {
                LogFilled(result.Value, doctorId);
            }
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogFillFailed(e, doctorId);
        }
        catch (OperationCanceledException)
        {
            // The worker is stopping. The next one goes on.
        }
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Created {Count} sessions for doctor {DoctorId}")]
    private partial void LogFilled(int count, string doctorId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The sessions of doctor {DoctorId} were not created. The next round tries again")]
    private partial void LogFillFailed(Exception exception, string doctorId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The weekly patterns cannot be read. The next round tries again")]
    private partial void LogListFailed(Exception exception);
}
