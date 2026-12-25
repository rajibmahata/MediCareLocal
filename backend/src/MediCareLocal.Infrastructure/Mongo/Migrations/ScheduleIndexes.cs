using MediCareLocal.Domain.Schedules;
using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class ScheduleIndexes : IMigration
{
    public string Id => "2026-12-24-schedule-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var templates = Builders<SessionTemplateDocument>.IndexKeys;
        await database.GetCollection<SessionTemplateDocument>(SessionTemplateDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<SessionTemplateDocument>(templates.Ascending(template => template.DoctorId)),
                new CreateIndexModel<SessionTemplateDocument>(templates.Ascending(template => template.AffiliationId)),
            ],
            cancellationToken);

        var daysOff = Builders<DayOffDocument>.IndexKeys;
        await database.GetCollection<DayOffDocument>(DayOffDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<DayOffDocument>(
                    daysOff.Ascending(day => day.AffiliationId).Ascending(day => day.Date), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<DayOffDocument>(daysOff.Ascending(day => day.DoctorId).Ascending(day => day.Date)),
            ],
            cancellationToken);

        // The two unique indexes are a second check of BR-4. They only see an equal start, so the first check is
        // the transaction that changes the schedule.
        var sessions = Builders<SessionDocument>.IndexKeys;
        await database.GetCollection<SessionDocument>(SessionDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<SessionDocument>(sessions.Ascending(session => session.DoctorId).Ascending(session => session.StartAt)),
                new CreateIndexModel<SessionDocument>(sessions.Ascending(session => session.ClinicId).Ascending(session => session.StartAt)),
                new CreateIndexModel<SessionDocument>(
                    sessions.Ascending(session => session.DoctorId).Ascending(session => session.StartAt),
                    new CreateIndexOptions<SessionDocument>
                    {
                        Name = "oneOpenSessionAtATime",
                        Unique = true,
                        PartialFilterExpression = Builders<SessionDocument>.Filter.Eq(session => session.Status, SessionStatus.Open),
                    }),
            ],
            cancellationToken);

        var slots = Builders<SlotDocument>.IndexKeys;
        await database.GetCollection<SlotDocument>(SlotDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<SlotDocument>(
                    slots.Ascending(slot => slot.DoctorId).Ascending(slot => slot.StartAt),
                    new CreateIndexOptions<SlotDocument>
                    {
                        Unique = true,
                        PartialFilterExpression = Builders<SlotDocument>.Filter.In(
                            slot => slot.Status, [SlotStatus.Open, SlotStatus.Held, SlotStatus.Booked]),
                    }),
                new CreateIndexModel<SlotDocument>(slots.Ascending(slot => slot.SessionId).Ascending(slot => slot.StartAt)),
                new CreateIndexModel<SlotDocument>(slots.Ascending(slot => slot.Status).Ascending(slot => slot.HoldExpiresAt)),
            ],
            cancellationToken);
    }
}
