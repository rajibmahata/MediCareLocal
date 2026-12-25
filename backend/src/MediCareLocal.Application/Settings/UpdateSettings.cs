using FluentValidation;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Settings;

namespace MediCareLocal.Application.Settings;

/// <summary>A setting that is empty stays as it is.</summary>
public sealed record UpdateSettings(int? HoldMinutes, int? HideLimit, int? MaxUpcomingBookings, IReadOnlyList<Locale>? Locales);

internal sealed class UpdateSettingsValidator : AbstractValidator<UpdateSettings>
{
    public UpdateSettingsValidator()
    {
        RuleFor(request => request.HoldMinutes)
            .InclusiveBetween(PlatformSettings.FewestHoldMinutes, PlatformSettings.MostHoldMinutes)
            .WithMessage($"{PlatformSettings.FewestHoldMinutes} to {PlatformSettings.MostHoldMinutes} minutes.");
        RuleFor(request => request.HideLimit)
            .InclusiveBetween(0, PlatformSettings.MostHides).WithMessage($"0 to {PlatformSettings.MostHides}.");
        RuleFor(request => request.MaxUpcomingBookings)
            .InclusiveBetween(1, PlatformSettings.MostUpcomingBookings).WithMessage($"1 to {PlatformSettings.MostUpcomingBookings}.");

        // Every text has English, so it is what people see when another language is missing.
        When(request => request.Locales is not null, () => RuleFor(request => request.Locales!)
            .Cascade(CascadeMode.Stop)
            .Must(locales => locales.Contains(Locale.En)).WithMessage("English is needed.")
            .Must(locales => locales.Distinct().Count() == locales.Count).WithMessage("Each language once.")
            .Must(locales => locales.All(ConsentNotices.IsWrittenIn)).WithMessage("Only languages that have a privacy notice."));
    }
}

public sealed class UpdateSettingsHandler(IUnitOfWork unitOfWork, ISettingsRepository settings, ICaller caller)
{
    private static readonly UpdateSettingsValidator Validator = new();

    public async Task<Result<PlatformSettings>> HandleAsync(UpdateSettings request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync(
            (transaction, cancel) => UpdateAsync(transaction, request, cancel), cancellationToken);
    }

    private async Task<Result<PlatformSettings>> UpdateAsync(
        ITransaction transaction, UpdateSettings request, CancellationToken cancellationToken)
    {
        var admin = caller.Actor.Id ?? throw new InvalidOperationException("Only an admin changes settings.");
        var before = await settings.FindAsync(cancellationToken);
        var after = new PlatformSettings
        {
            HoldMinutes = request.HoldMinutes ?? before.HoldMinutes,
            HideLimit = request.HideLimit ?? before.HideLimit,
            MaxUpcomingBookings = request.MaxUpcomingBookings ?? before.MaxUpcomingBookings,
            Locales = request.Locales?.Order().ToList() ?? before.Locales,
        };
        foreach (var key in await settings.SaveAsync(before, after, admin, cancellationToken))
        {
            transaction.Audit(new AuditEntry("SETTING_CHANGED", "setting", key, "value"));
        }

        return after;
    }
}
