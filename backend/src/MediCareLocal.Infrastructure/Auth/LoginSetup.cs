using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Infrastructure.Privacy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.Infrastructure.Auth;

public static class LoginSetup
{
    /// <summary>Adds what login needs. Only the API has the signing key, so the worker does not call this.</summary>
    public static IServiceCollection AddLogin(this IServiceCollection services, IConfiguration configuration, bool isProduction)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.Section))
            .Validate(o => KeyRules.IsGood(o.SigningKey, isProduction), $"Jwt:SigningKey {KeyRules.Message}")
            .ValidateOnStart();
        services.AddStaffAccounts(configuration, isProduction);

        services.AddSingleton<IPasswords, Passwords>();
        services.AddSingleton<ILeakedPasswords>(provider =>
            ActivatorUtilities.CreateInstance<LeakedPasswords>(provider, LeakedPasswords.NewClient()));
        services.AddSingleton<IAccessTokens, AccessTokens>();
        services.AddScoped<IOtpRepository, OtpRepository>();
        services.AddScoped<IPatientRepository, PatientRepository>();
        services.AddScoped<IConsentRepository, ConsentRepository>();
        services.AddSingleton<IOtpSender, OtpSender>();
        return services;
    }
}
