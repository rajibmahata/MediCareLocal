using MediCareLocal.Application.Doctors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.Infrastructure.Certificates;

public static class CertificateSetup
{
    /// <summary>Adds the encrypted files. They need the protected fields of <c>AddStaffAccounts</c>.</summary>
    public static IServiceCollection AddCertificates(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CertificateOptions>()
            .Bind(configuration.GetSection(CertificateOptions.Section))
            .Validate(o => Path.IsPathFullyQualified(o.Path), "Certificates:Path is missing or is not a full path.")
            .Validate(o => o.CleanEvery > TimeSpan.Zero, "Certificates:CleanEvery needs a time above zero.")
            .ValidateOnStart();
        return services.AddSingleton<ICertificateStore, CertificateStore>();
    }

    /// <summary>Adds the deletion after 30 days. Only the worker has it. Call it after the migrations are added.</summary>
    public static IServiceCollection AddCertificateCleaning(this IServiceCollection services) =>
        services
            .AddScoped<DeleteOldCertificatesHandler>()
            .AddHostedService<CertificateCleaner>();
}
