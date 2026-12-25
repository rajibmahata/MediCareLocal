using MediCareLocal.Application.Admin;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Reviews;
using MediCareLocal.Application.Schedules;
using MediCareLocal.Application.Search;
using MediCareLocal.Application.Settings;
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
            .AddScoped<SearchClinicsHandler>()
            .AddScoped<SuggestAreasHandler>()
            .AddScoped<GetPublicClinicHandler>()
            .AddScoped<GetPublicDoctorHandler>()
            .AddScoped<ListFreeSlotsHandler>()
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
            .AddScoped<ScheduleChanges>()
            .AddScoped<ListSessionsHandler>()
            .AddScoped<SetWeeklyPatternHandler>()
            .AddScoped<SetDayOffHandler>()
            .AddScoped<CreateSessionHandler>()
            .AddScoped<PreviewSessionChangeHandler>()
            .AddScoped<CancelSessionHandler>()
            .AddScoped<HoldSlotHandler>()
            .AddScoped<ReleaseHoldHandler>()
            .AddScoped<ConfirmBookingHandler>()
            .AddScoped<HeldSlotBooking>()
            .AddScoped<BookingLimit>()
            .AddScoped<ListMyBookingsHandler>()
            .AddScoped<CancelBookingHandler>()
            .AddScoped<RescheduleBookingHandler>()
            .AddScoped<OpenBookingLinkHandler>()
            .AddScoped<BookingCancellation>()
            .AddScoped<ChangeBookingStatusHandler>()
            .AddScoped<SubmitReviewHandler>()
            .AddScoped<ReplyToReviewHandler>()
            .AddScoped<SetReviewVisibilityHandler>()
            .AddScoped<ListPublicReviewsHandler>()
            .AddScoped<ListOwnReviewsHandler>()
            .AddScoped<ReadApprovalQueueHandler>()
            .AddScoped<ReviewClinicHandler>()
            .AddScoped<UpdateSettingsHandler>()
            .AddScoped<RootAdmins>()
            .AddScoped<CreateAdminHandler>()
            .AddScoped<UpdateAdminHandler>()
            .AddScoped<ResetTotpHandler>()
            .AddScoped<UserSessions>()
            .AddScoped<StaffSuspension>()
            .AddScoped<RefreshSessionHandler>()
            .AddScoped<LogoutHandler>();

    /// <summary>Adds the use cases that the worker starts by itself.</summary>
    public static IServiceCollection AddWorkerUseCases(this IServiceCollection services) =>
        services
            .AddScoped<ScheduleChanges>()
            .AddScoped<FillScheduleHandler>()
            .AddScoped<RefreshRankingHandler>()
            .AddScoped<FreeExpiredHoldsHandler>()
            .AddScoped<CloseDayHandler>();
}
