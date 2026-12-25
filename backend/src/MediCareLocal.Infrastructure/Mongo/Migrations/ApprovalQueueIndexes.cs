using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>The queue of the admins is sorted by <c>submittedAt</c>. Clinics and doctors from before it had none.</summary>
internal sealed class ApprovalQueueIndexes : IMigration
{
    // Runs after DoctorIndexes, which makes the collection of the doctors again and so removes older indexes.
    public string Id => "2026-12-25-approval-queue-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        await FillAsync(database.GetCollection<ClinicDocument>(ClinicDocument.Collection), cancellationToken);
        await FillAsync(database.GetCollection<DoctorDocument>(DoctorDocument.Collection), cancellationToken);

        var clinics = Builders<ClinicDocument>.IndexKeys;
        await database.GetCollection<ClinicDocument>(ClinicDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<ClinicDocument>(
                clinics.Ascending(clinic => clinic.Status).Ascending(clinic => clinic.SubmittedAt).Ascending(clinic => clinic.Id)),
            cancellationToken: cancellationToken);
        var doctors = Builders<DoctorDocument>.IndexKeys;
        await database.GetCollection<DoctorDocument>(DoctorDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<DoctorDocument>(
                doctors.Ascending(doctor => doctor.VerificationStatus).Ascending(doctor => doctor.SubmittedAt).Ascending(doctor => doctor.Id)),
            cancellationToken: cancellationToken);
    }

    // The best that is known: when the clinic or doctor was added.
    private static Task<UpdateResult> FillAsync<T>(IMongoCollection<T> collection, CancellationToken cancellationToken) =>
        collection.UpdateManyAsync(
            new BsonDocument("submittedAt", BsonNull.Value),
            Builders<T>.Update.Pipeline(new BsonDocumentStagePipelineDefinition<T, T>(
                [new BsonDocument("$set", new BsonDocument("submittedAt", "$createdAt"))])),
            cancellationToken: cancellationToken);
}
