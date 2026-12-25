using MediCareLocal.Application;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.Infrastructure.Auth;

public static class StaffSetup
{
    /// <summary>
    /// Adds the protected fields, the staff accounts and their invitations. The API needs them for the
    /// login, and the worker to write the emails.
    /// </summary>
    public static IServiceCollection AddStaffAccounts(this IServiceCollection services, IConfiguration configuration, bool isProduction)
    {
        services.AddOptions<FieldOptions>()
            .Bind(configuration.GetSection(FieldOptions.Section))
            .Validate(o => KeyRules.IsGood(o.EncryptionKey, isProduction), $"Fields:EncryptionKey {KeyRules.Message}")
            .ValidateOnStart();
        services.AddOptions<AppOptions>()
            .Bind(configuration.GetSection(AppOptions.Section))
            .Validate(o => o.HasValidPublicUrl(), "App:PublicUrl is missing or is not a web address.")
            .ValidateOnStart();

        services.AddSingleton<ISecrets, Secrets>();
        services.AddSingleton<IAppInfo, AppInfo>();
        services.AddSingleton<IPasswords, Passwords>();
        services.AddSingleton<StaffLinkToken>();
        services.AddSingleton<BookingLink>();
        services.AddScoped<IStaffUserRepository, StaffUserRepository>();
        services.AddScoped<IStaffLinkRepository, StaffLinkRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<StaffInvitations>();
        services.AddScoped<StaffTotpReset>();
        services.AddScoped<INotificationPlanner, StaffInvitedPlanner>();
        services.AddScoped<INotificationPlanner, PasswordResetPlanner>();
        services.AddScoped<INotificationPlanner, TotpResetPlanner>();
        return services;
    }
}
