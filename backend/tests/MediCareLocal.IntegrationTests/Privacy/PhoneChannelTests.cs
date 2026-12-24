using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;

namespace MediCareLocal.IntegrationTests.Privacy;

/// <summary>QA-PRIV-02, from the outbox to the sender. A test planner stands in until bookings exist.</summary>
public sealed class PhoneChannelTests(SharedDependencies shared)
{
    private const string PatientId = "65f0c0ffee65f0c0ffee65f3";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WhatsappConsentWithdrawn_TheNextMessageIsAnSms()
    {
        await using var worker = new TestWorker(shared, TestWorker.NewName(), planner: typeof(ConsentPlanner));
        await worker.StartAsync();

        await worker.Confirm("65f0c0ffee65f0c0ffee65b1");
        Assert.Equal("SMS", await ChannelOf(worker, "65f0c0ffee65f0c0ffee65b1"));

        var consent = new Consent(
            EntityId.New(), ConsentSubject.Patient, PatientId, ConsentPurposes.WhatsappMessages, ConsentNotices.CurrentVersion, Locale.En, DateTime.UtcNow);
        await Save(worker, consent, (consents, cancel) => consents.AddAsync(consent, cancel));
        await worker.Confirm("65f0c0ffee65f0c0ffee65b2");
        Assert.Equal("WHATSAPP", await ChannelOf(worker, "65f0c0ffee65f0c0ffee65b2"));

        consent.Withdraw(DateTime.UtcNow);
        await Save(worker, consent, (consents, cancel) => consents.SaveAsync(consent, cancel));
        await worker.Confirm("65f0c0ffee65f0c0ffee65b3");
        Assert.Equal("SMS", await ChannelOf(worker, "65f0c0ffee65f0c0ffee65b3"));
    }

    private static async Task<string> ChannelOf(TestWorker worker, string booking)
    {
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Any(message => message["text"] == booking));
        return Assert.Single(await worker.All("fakeMessages"), message => message["text"] == booking)["channel"].AsString;
    }

    private static async Task Save(TestWorker worker, Consent consent, Func<IConsentRepository, CancellationToken, Task> save)
    {
        await using var scope = worker.NewScope();
        var consents = scope.ServiceProvider.GetRequiredService<IConsentRepository>();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().RunAsync(
            async (transaction, cancel) =>
            {
                await save(consents, cancel);
                transaction.Audit(new AuditEntry("CONSENT_CHANGED", "consent", consent.Id));
                return Result.Success(0);
            },
            Cancel);
    }

    private sealed class ConsentPlanner(PhoneChannel phone) : INotificationPlanner
    {
        public string EventType => "BOOKING_CONFIRMED";

        public async Task<IReadOnlyList<PlannedNotification>> PlanAsync(
            IReadOnlyDictionary<string, string> ids, CancellationToken cancellationToken) =>
        [
            PlannedNotification.Send(
                new Recipient(RecipientType.Patient, PatientId),
                await phone.ForPatientAsync(PatientId, cancellationToken),
                new OutgoingMessage { To = "+910000000000", Template = "booking_confirmed", Locale = "en", Text = ids["bookingId"] },
                templateVersion: 1),
        ];
    }
}
