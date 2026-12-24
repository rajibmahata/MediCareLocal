using MediCareLocal.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.Application;

public static class UseCaseSetup
{
    /// <summary>Adds the use cases that people start through the API.</summary>
    public static IServiceCollection AddUseCases(this IServiceCollection services) =>
        services
            .AddScoped<RequestOtpHandler>()
            .AddScoped<VerifyOtpHandler>()
            .AddScoped<StaffPasswordCheck>()
            .AddScoped<StaffLoginHandler>()
            .AddScoped<EnrolTotpHandler>()
            .AddScoped<AcceptInvitationHandler>()
            .AddScoped<RequestPasswordResetHandler>();
}
