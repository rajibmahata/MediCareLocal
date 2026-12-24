using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Privacy;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.Application;

public static class UseCaseSetup
{
    /// <summary>Adds the use cases that people start through the API.</summary>
    public static IServiceCollection AddUseCases(this IServiceCollection services) =>
        services
            .AddScoped<RequestOtpHandler>()
            .AddScoped<VerifyOtpHandler>()
            .AddScoped<SetConsentHandler>()
            .AddScoped<StaffConsent>()
            .AddScoped<CreateCategoryHandler>()
            .AddScoped<UpdateCategoryHandler>()
            .AddScoped<DeleteCategoryHandler>()
            .AddScoped<StaffPasswordCheck>()
            .AddScoped<StaffLoginHandler>()
            .AddScoped<EnrolTotpHandler>()
            .AddScoped<AcceptInvitationHandler>()
            .AddScoped<RequestPasswordResetHandler>()
            .AddScoped<PinCentres>()
            .AddScoped<NewClinics>()
            .AddScoped<RegisterClinicHandler>()
            .AddScoped<AdminCreateClinicHandler>()
            .AddScoped<DecideClinicHandler>()
            .AddScoped<UpdateOwnClinicHandler>()
            .AddScoped<ResubmitClinicHandler>()
            .AddScoped<InviteFrontDeskHandler>()
            .AddScoped<InvitationLimit>()
            .AddScoped<AddDoctorHandler>()
            .AddScoped<UpdateOwnDoctorHandler>()
            .AddScoped<DecideAffiliationHandler>()
            .AddScoped<CorrectRegistrationHandler>()
            .AddScoped<UploadCertificateHandler>()
            .AddScoped<ReviewDoctorHandler>()
            .AddScoped<ViewCertificateHandler>()
            .AddScoped<DecideDoctorHandler>()
            .AddScoped<UserSessions>()
            .AddScoped<StaffSuspension>()
            .AddScoped<RefreshSessionHandler>()
            .AddScoped<LogoutHandler>();
}
