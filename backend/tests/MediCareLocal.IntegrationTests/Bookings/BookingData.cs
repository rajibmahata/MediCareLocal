using System.Security.Cryptography;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Bookings;
using MediCareLocal.Infrastructure.Schedules;
using MediCareLocal.IntegrationTests.Access;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Bookings;

/// <summary>Records for tests about bookings, all with the ids of one owner.</summary>
internal static class BookingData
{
    public const string PatientName = "Meena Das";
    public const string PatientEmail = "meena@example.com";
    public const string PatientPhone = "+916000000002";

    // The same key as in Dependencies.Settings.
    private static readonly Secrets Secrets =
        new(Options.Create(new FieldOptions { EncryptionKey = "field-key-that-only-the-tests-use" }));

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>The part of a link in a message that comes after <c>#token=</c>.</summary>
    public static string LinkTokenOf(string bookingId) => $"{bookingId}.{Secrets.Hash("booking.link", bookingId)[..32]}";

    public static Task SavePatient(IMongoDatabase database, string id, PatientStatus status = PatientStatus.Active, string? phone = null) =>
        database.GetCollection<PatientDocument>(PatientDocument.Collection).InsertOneAsync(
            new PatientDocument
            {
                Id = ObjectId.Parse(id),
                Name = PatientName,
                Email = PatientEmail,

                // An active phone belongs to one patient.
                Phone = phone ?? $"+91{RandomNumberGenerator.GetInt32(100_000_000, 999_999_999)}0",
                PhoneVerifiedAt = DateTime.UtcNow,
                Locale = Locale.En,
                AdultConfirmedAt = DateTime.UtcNow,
                Status = status,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);

    /// <summary>A slot that is held, with the record of who holds it, as the hold endpoint leaves them.</summary>
    public static async Task<(string SlotId, string Token)> SaveHeldSlot(
        IMongoDatabase database, TenantOwner owner, DateTime? startAt = null, string? sessionId = null)
    {
        var (id, token, now) = (EntityId.New(), $"token-{EntityId.New()}", DateTime.UtcNow);
        var hash = Secrets.Hash("hold.token", token);

        // At a time of its own, because a doctor has one slot at a time.
        var start = startAt ?? now.AddDays(1).AddMilliseconds(RandomNumberGenerator.GetInt32(1_000_000_000));
        await database.GetCollection<SlotDocument>(SlotDocument.Collection).InsertOneAsync(
            new SlotDocument
            {
                Id = ObjectId.Parse(id),
                SessionId = ObjectId.Parse(sessionId ?? EntityId.New()),
                ClinicId = ObjectId.Parse(owner.ClinicId),
                DoctorId = ObjectId.Parse(owner.DoctorId),
                ServiceDate = ScheduleText.Of(IndiaTime.DateOf(start)),
                StartAt = start,
                EndAt = start.AddMinutes(15),
                Status = SlotStatus.Held,
                HoldTokenHash = hash,
                HoldExpiresAt = now.AddMinutes(5),
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: Cancel);
        await database.GetCollection<HoldOwnerDocument>(HoldOwnerDocument.Collection).InsertOneAsync(
            new HoldOwnerDocument
            {
                Id = $"device-{id}",
                SlotId = ObjectId.Parse(id),
                HoldTokenHash = hash,
                ExpiresAt = now.AddMinutes(5),
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: Cancel);
        return (id, token);
    }

    public static async Task<BookingDocument> SaveBooking(
        IMongoDatabase database,
        TenantOwner owner,
        DateTime? startAt = null,
        BookingStatus status = BookingStatus.Confirmed,
        string? sessionId = null,
        int? serialNumber = null)
    {
        var start = startAt ?? DateTime.UtcNow.AddDays(1);
        var booking = new BookingDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            PatientId = ObjectId.Parse(owner.PatientId),
            ClinicId = ObjectId.Parse(owner.ClinicId),
            DoctorId = ObjectId.Parse(owner.DoctorId),
            SessionId = ObjectId.Parse(sessionId ?? EntityId.New()),
            SlotId = ObjectId.Parse(EntityId.New()),
            ServiceDate = ScheduleText.Of(IndiaTime.DateOf(start)),
            StartAt = start,
            SerialNumber = serialNumber ?? RandomNumberGenerator.GetInt32(1_000, int.MaxValue),
            BookingFor = BookingFor.Self,
            Status = status,
            StatusHistory = [new StatusChange(status, DateTime.UtcNow.AddMinutes(-1))],
            SlotActive = status is BookingStatus.Confirmed or BookingStatus.Waiting or BookingStatus.InProgress or BookingStatus.Done,
            IdempotencyKey = Guid.NewGuid().ToString(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        await database.GetCollection<BookingDocument>(BookingDocument.Collection).InsertOneAsync(booking, cancellationToken: Cancel);
        return booking;
    }
}
