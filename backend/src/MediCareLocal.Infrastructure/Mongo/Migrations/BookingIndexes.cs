using MediCareLocal.Infrastructure.Bookings;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class BookingIndexes : IMigration
{
    public string Id => "2026-12-24-booking-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var bookings = Builders<BookingDocument>.IndexKeys;
        await database.GetCollection<BookingDocument>(BookingDocument.Collection).Indexes.CreateManyAsync(
            [
                // A second check of BR-3. The first one is the change of the slot itself.
                new CreateIndexModel<BookingDocument>(
                    bookings.Ascending(booking => booking.SlotId),
                    new CreateIndexOptions<BookingDocument>
                    {
                        Unique = true,
                        PartialFilterExpression = Builders<BookingDocument>.Filter.Eq(booking => booking.SlotActive, true),
                    }),
                new CreateIndexModel<BookingDocument>(
                    bookings.Ascending(booking => booking.PatientId).Descending(booking => booking.StartAt).Descending(booking => booking.Id)),
                new CreateIndexModel<BookingDocument>(
                    bookings.Ascending(booking => booking.ClinicId).Ascending(booking => booking.ServiceDate).Ascending(booking => booking.SerialNumber)),
                new CreateIndexModel<BookingDocument>(
                    bookings.Ascending(booking => booking.DoctorId)
                        .Ascending(booking => booking.ClinicId)
                        .Ascending(booking => booking.ServiceDate)
                        .Ascending(booking => booking.SerialNumber),
                    new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<BookingDocument>(
                    bookings.Ascending(booking => booking.PatientId).Ascending(booking => booking.IdempotencyKey),
                    new CreateIndexOptions { Unique = true }),
            ],
            cancellationToken);
    }
}
