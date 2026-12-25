using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Bookings;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Privacy;

/// <summary>QA-PRIV-02, from the outbox to the sender, with the real planners of the events that a patient gets.</summary>
public sealed class PhoneChannelTests(SharedDependencies shared)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("BOOKING_CONFIRMED", BookingStatus.Confirmed)]
    [InlineData("BOOKING_CANCELLED", BookingStatus.Cancelled)]
    public async Task WhatsappConsentWithdrawn_TheNextMessageIsAnSms(string eventType, BookingStatus status)
    {
        await using var worker = new TestWorker(shared, TestWorker.NewName(), planner: typeof(BookingConfirmedPlanner));
        await worker.StartAsync();
        var database = worker.Services.GetRequiredService<IMongoDatabase>();
        var patient = TenantOwner.New(UserRole.Patient);
        await TenantCases.SaveActiveLink(database, patient);
        await BookingData.SavePatient(database, patient.PatientId);
        var booking = (await BookingData.SaveBooking(database, patient, status: status)).Id.ToString();
        Assert.Equal(["SMS"], await PhoneChannelsAfter(worker, eventType, booking, patient));

        var consent = new Consent(
            EntityId.New(), ConsentSubject.Patient, patient.PatientId, ConsentPurposes.WhatsappMessages, ConsentNotices.CurrentVersion, Locale.En, DateTime.UtcNow);
        await Save(worker, consent, (consents, cancel) => consents.AddAsync(consent, cancel));
        Assert.Equal(["SMS", "WHATSAPP"], await PhoneChannelsAfter(worker, eventType, booking, patient));

        consent.Withdraw(DateTime.UtcNow);
        await Save(worker, consent, (consents, cancel) => consents.SaveAsync(consent, cancel));
        Assert.Equal(["SMS", "WHATSAPP", "SMS"], await PhoneChannelsAfter(worker, eventType, booking, patient));
    }

    /// <summary>Saves one more event, and returns how the patient was reached by phone so far.</summary>
    private static async Task<string[]> PhoneChannelsAfter(TestWorker worker, string eventType, string booking, TenantOwner patient)
    {
        var before = (await Sent(worker, patient)).Count;
        await worker.Confirm(booking, eventType);
        await Eventually.IsTrue(async () => (await Sent(worker, patient)).Count == before + 2);
        return [.. (await Sent(worker, patient)).Select(record => record["channel"].AsString).Where(channel => channel != "EMAIL")];
    }

    // In the order of the events, because one event is finished before the next is saved.
    private static async Task<List<BsonDocument>> Sent(TestWorker worker, TenantOwner patient) =>
        [.. (await worker.All("notifications"))
            .Where(record => record["recipientId"] == ObjectId.Parse(patient.PatientId) && record["status"].AsString is ("SENT" or "DELIVERED"))
            .OrderBy(record => record["createdAt"].ToUniversalTime())];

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
}
