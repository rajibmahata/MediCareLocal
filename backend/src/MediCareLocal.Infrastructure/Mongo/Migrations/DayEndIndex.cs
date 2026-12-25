using MediCareLocal.Infrastructure.Bookings;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>For the worker, which looks for bookings that are still open after their date.</summary>
internal sealed class DayEndIndex : IMigration
{
    public string Id => "2026-12-24-day-end-index";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken) =>
        database.GetCollection<BookingDocument>(BookingDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<BookingDocument>(
                Builders<BookingDocument>.IndexKeys.Ascending(booking => booking.Status).Ascending(booking => booking.ServiceDate)),
            cancellationToken: cancellationToken);
}
