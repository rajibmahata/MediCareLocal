using MediCareLocal.Domain.Auth;
using MediCareLocal.Infrastructure.Auth;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class PatientLoginIndexes : IMigration
{
    // A challenge is kept for 10 minutes, and it is valid for the first 5.
    private static readonly TimeSpan KeepExpiredChallenge = TimeSpan.FromMinutes(10) - OtpChallenge.ValidFor;

    public string Id => "2026-12-24-patient-login-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        await database.GetCollection<PatientDocument>(PatientDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<PatientDocument>(
                Builders<PatientDocument>.IndexKeys.Ascending(patient => patient.Phone),
                new CreateIndexOptions<PatientDocument>
                {
                    Unique = true,
                    PartialFilterExpression = Builders<PatientDocument>.Filter.Eq(patient => patient.Status, PatientStatus.Active),
                }),
            cancellationToken: cancellationToken);

        await ExpireAsync(database, OtpChallengeDocument.Collection, KeepExpiredChallenge, cancellationToken);
        await ExpireAsync(database, OtpSendLimitDocument.Collection, TimeSpan.Zero, cancellationToken);
    }

    private static async Task ExpireAsync(
        IMongoDatabase database, string collection, TimeSpan after, CancellationToken cancellationToken) =>
        await database.GetCollection<BsonDocument>(collection).Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Ascending("expiresAt"), new CreateIndexOptions { ExpireAfter = after }),
            cancellationToken: cancellationToken);
}
