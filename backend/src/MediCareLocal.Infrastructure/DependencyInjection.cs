using MediCareLocal.Application.Admin;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Reviews;
using MediCareLocal.Application.Schedules;
using MediCareLocal.Application.Search;
using MediCareLocal.Application.Settings;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Admin;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Bookings;
using MediCareLocal.Infrastructure.Certificates;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Messaging;
using MediCareLocal.Infrastructure.Mongo;
using MediCareLocal.Infrastructure.Mongo.Migrations;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MediCareLocal.Infrastructure.Notifications;
using MediCareLocal.Infrastructure.Privacy;
using MediCareLocal.Infrastructure.Reviews;
using MediCareLocal.Infrastructure.Schedules;
using MediCareLocal.Infrastructure.Search;
using MediCareLocal.Infrastructure.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Tag of the health checks that must pass before the process takes work.</summary>
    public const string ReadyTag = "ready";

    private static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Adds MongoDB with its transactions and migrations, RabbitMQ, their health checks, and the senders of
    /// messages. The process itself adds an <see cref="ICaller"/>, which says who does the work. Missing or wrong settings stop the
    /// process at startup, with a message that names the setting and never its value.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MongoOptions>()
            .Bind(configuration.GetSection(MongoOptions.Section))
            .Validate(o => o.HasValidConnectionString(), "Mongo:ConnectionString is missing or is not a MongoDB address.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Database), "Mongo:Database is missing.")
            .ValidateOnStart();

        services.AddOptions<RabbitOptions>()
            .Bind(configuration.GetSection(RabbitOptions.Section))
            .Validate(o => o.HasValidUri(), "Rabbit:Uri is missing or is not an amqp address.")
            .ValidateOnStart();

        services.AddOptions<MessagingOptions>()
            .Bind(configuration.GetSection(MessagingOptions.Section))
            .PostConfigure<IServiceProvider>((options, provider) =>
            {
                if (string.IsNullOrEmpty(options.Provider) && provider.GetService<IHostEnvironment>()?.IsProduction() == false)
                {
                    options.Provider = MessagingOptions.Fake;
                }
            })
            .Validate(o => o.HasKnownProvider(), "Messaging:Provider is missing or unknown. The only one so far is fake.")
            .Validate<IServiceProvider>(
                (o, provider) => o.HasGoodWebhookSecret(provider.GetService<IHostEnvironment>()?.IsProduction() == true),
                $"Messaging:WebhookSecret {KeyRules.Message}")
            .ValidateOnStart();

        services.AddSingleton<IMongoClient>(provider =>
            new MongoClient(provider.GetRequiredService<IOptions<MongoOptions>>().Value.ConnectionString));
        services.AddSingleton(provider =>
            provider.GetRequiredService<IMongoClient>()
                .GetDatabase(provider.GetRequiredService<IOptions<MongoOptions>>().Value.Database));
        services.AddSingleton<RabbitConnection>();
        services.TryAddSingleton(TimeProvider.System);

        MongoConventions.Register();
        services.AddScoped<MongoSession>();
        services.AddScoped<TenantFilter>();
        services.AddScoped<IUnitOfWork, MongoUnitOfWork>();
        services.AddScoped<IPinCodeRepository, PinCodeRepository>();
        services.AddSingleton<IPinCodeFile, PinCodeCsv>();
        services.AddScoped<IAreaDirectory, AreaDirectory>();
        services.AddScoped<IClinicSearch, ClinicSearch>();
        services.AddScoped<IPublicListing, PublicListing>();
        services.AddScoped<IFreeTimes, FreeTimeReader>();
        services.AddScoped<IRankingRepository, RankingRepository>();
        services.AddScoped<IClinicRepository, ClinicRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IDoctorRepository, DoctorRepository>();
        services.AddScoped<IAffiliationRepository, AffiliationRepository>();
        services.AddScoped<ICertificateRepository, CertificateRepository>();
        services.AddScoped<IScheduleRepository, ScheduleRepository>();
        services.AddScoped<ISlotRepository, SlotRepository>();
        services.AddScoped<ISettings, SettingsRepository>();
        services.AddScoped<ISettingsRepository, SettingsRepository>();
        services.AddScoped<IWaitingApprovals, WaitingApprovals>();
        services.AddScoped<IPatientRepository, PatientRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IQueueRepository, QueueRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IConsentRepository, ConsentRepository>();
        services.AddScoped<IDataRequestRepository, DataRequestRepository>();
        services.AddSingleton<IConsentLookup, ConsentLookup>();
        services.AddSingleton<PhoneChannel>();
        foreach (var migration in typeof(IMigration).Assembly.GetTypes()
            .Where(type => type.IsClass && type.IsAssignableTo(typeof(IMigration))))
        {
            services.AddSingleton(typeof(IMigration), migration);
        }

        services.AddHostedService<MigrationRunner>();

        foreach (var channel in Enum.GetValues<NotificationChannel>())
        {
            services.AddSingleton<INotificationSender>(provider =>
                ActivatorUtilities.CreateInstance<FakeNotificationSender>(provider, channel));
        }

        services.AddScoped<IDeliveryReports, MongoDeliveryReports>();
        services.AddSingleton<IMessagingWebhook, SignedWebhook>();

        services.AddHealthChecks()
            .AddCheck<MongoHealthCheck>("mongodb", tags: [ReadyTag], timeout: HealthCheckTimeout)
            .AddCheck<RabbitHealthCheck>("rabbitmq", tags: [ReadyTag], timeout: HealthCheckTimeout);

        return services;
    }

    /// <summary>
    /// Adds the way from the outbox to the people: publisher, queue and consumer. Only the worker
    /// has it. Call it after <see cref="AddInfrastructure"/>, so that the migrations run first.
    /// </summary>
    public static IServiceCollection AddNotificationDelivery(this IServiceCollection services)
    {
        services.AddOptions<NotificationQueueOptions>();
        services.AddSingleton<NotificationQueues>();
        services.AddSingleton<OutboxStore>();
        services.AddSingleton<INotificationLog, MongoNotificationLog>();
        services.AddScoped<DeliverEvent>();
        services.AddScoped<INotificationPlanner, ClinicSubmittedPlanner>();
        services.AddScoped<INotificationPlanner, ClinicDecidedPlanner>();
        services.AddScoped<INotificationPlanner, AffiliationRequestedPlanner>();
        services.AddScoped<INotificationPlanner, DoctorDecidedPlanner>();
        services.AddScoped<BookingMessages>();
        services.AddScoped<INotificationPlanner, BookingConfirmedPlanner>();
        services.AddScoped<INotificationPlanner, BookingCancelledPlanner>();
        services.AddScoped<INotificationPlanner, ScheduleChangedPlanner>();
        services.AddScoped<INotificationPlanner, ReviewRequestPlanner>();
        services.AddScoped<INotificationPlanner, ReviewPostedPlanner>();
        services.AddHostedService<OutboxPublisher>();
        services.AddHostedService<EventConsumer>();
        services.AddHostedService<UndeliveredMessages>();
        return services;
    }
}
