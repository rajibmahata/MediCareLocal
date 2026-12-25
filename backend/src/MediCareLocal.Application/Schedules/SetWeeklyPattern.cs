using System.Globalization;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Schedules;

/// <summary>One line of a pattern as it was sent. Times are such as 18:00.</summary>
public sealed record TemplateInput(
    int Weekday, string StartTime, string EndTime, int SlotMinutes, DateOnly ValidFrom, DateOnly? ValidTo);

/// <summary>
/// Replaces the weekly pattern of a doctor at one clinic. Sessions that the new pattern has too stay as they
/// are, with their bookings. The patients of a session that ends are asked for a new time. The sessions of the next 30 days change at once, and the worker adds the later ones.
/// </summary>
public sealed class SetWeeklyPatternHandler(
    IUnitOfWork unitOfWork, IScheduleRepository schedules, ScheduleChanges changes, TimeProvider time)
{
    // Seven each day, or fewer with a change from a later date on. More than this is a mistake.
    private const int MostTemplates = 49;

    public async Task<Result<IReadOnlyList<WeeklyTemplate>>> HandleAsync(
        string affiliationId, IReadOnlyList<TemplateInput> inputs, CancellationToken cancellationToken)
    {
        if (inputs.Count > MostTemplates)
        {
            return ScheduleErrors.Invalid("templates", $"Up to {MostTemplates}.");
        }

        var templates = new List<WeeklyTemplate>();
        for (var i = 0; i < inputs.Count; i++)
        {
            if (Read(inputs[i], out var template) is var (field, problem))
            {
                return ScheduleErrors.Invalid($"{i.ToString(CultureInfo.InvariantCulture)}.{field}", problem);
            }

            templates.Add(template!);
        }

        IReadOnlyList<WeeklyTemplate> sorted =
            [.. templates.OrderBy(template => template.Weekday).ThenBy(template => template.StartTime).ThenBy(template => template.ValidFrom)];
        return await unitOfWork.RunAsync(
            (transaction, cancel) => SetAsync(transaction, affiliationId, sorted, cancel), cancellationToken);
    }

    private async Task<Result<IReadOnlyList<WeeklyTemplate>>> SetAsync(
        ITransaction transaction, string affiliationId, IReadOnlyList<WeeklyTemplate> templates, CancellationToken cancellationToken)
    {
        var found = await changes.FindLinkAsync(affiliationId, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var link = found.Value;
        await schedules.LockAsync(link.DoctorId, cancellationToken);
        var schedule = await schedules.FindScheduleAsync(link.DoctorId, cancellationToken);
        var pattern = schedule.PatternOf(link) with { Templates = templates };
        var replanned = await changes.ReplanAsync(
            transaction, schedule, pattern, schedule.With(pattern).Outdated(link), CancelReason.PatternChanged, cancellationToken);
        if (!replanned.IsSuccess)
        {
            return replanned.Error;
        }

        await schedules.ReplaceTemplatesAsync(link, templates, cancellationToken);
        transaction.Audit(new AuditEntry("WEEKLY_PATTERN_SET", "affiliation", link.AffiliationId, "templates"));
        return Result.Success(templates);
    }

    /// <summary>The first field that is wrong, with the problem. Nothing when the template is fine.</summary>
    private (string Field, string Problem)? Read(TemplateInput? input, out WeeklyTemplate? template)
    {
        template = null;
        if (input?.Weekday is not (>= 1 and <= 7))
        {
            return ("weekday", "1 for Monday to 7 for Sunday.");
        }

        if (TimeOf(input.StartTime) is not { } start)
        {
            return ("startTime", "A time such as 18:00.");
        }

        if (!ScheduleRules.IsSlotLength(input.SlotMinutes))
        {
            return ("slotMinutes", ScheduleRules.SlotLength);
        }

        if (TimeOf(input.EndTime) is not { } end || end <= start || end - start < TimeSpan.FromMinutes(input.SlotMinutes))
        {
            return ("endTime", "A time such as 21:00, later on the same day, with room for one visit.");
        }

        // A pattern that is sent back unchanged can have started long ago.
        if (input.ValidFrom > time.Today().AddDays(ScheduleRules.MostDaysAhead))
        {
            return ("validFrom", $"Up to {ScheduleRules.MostDaysAhead} days ahead.");
        }

        if (input.ValidTo < input.ValidFrom)
        {
            return ("validTo", "Not before validFrom.");
        }

        template = new WeeklyTemplate(input.Weekday, start, end, input.SlotMinutes, input.ValidFrom, input.ValidTo);
        return null;
    }

    private static TimeOnly? TimeOf(string? text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
}
