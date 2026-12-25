using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Search;

/// <summary>No tenant filter here: only the worker uses it, for all doctors.</summary>
internal sealed class RankingRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IRankingRepository
{
    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    public async Task<double> ReadPlatformAverageAsync(CancellationToken cancellationToken)
    {
        var total = await _doctors.Aggregate(session.ForRead())
            .Group(_ => 1, all => new { Sum = all.Sum(doctor => (long)doctor.RatingSum), Count = all.Sum(doctor => (long)doctor.RatingCount) })
            .FirstOrDefaultAsync(cancellationToken);
        return total is null || total.Count == 0 ? 0 : (double)total.Sum / total.Count;
    }

    // Without a limit, because every score can change.
    public async Task<IReadOnlyList<RankedDoctor>> ListAsync(CancellationToken cancellationToken)
    {
        var doctors = await _doctors.Find(session.ForRead(), FilterDefinition<DoctorDocument>.Empty)
            .Project(doctor => new { doctor.Id, doctor.RatingSum, doctor.RatingCount, doctor.RankScore })
            .ToListAsync(cancellationToken);
        return [.. doctors.Select(doctor => new RankedDoctor(
            doctor.Id.ToString(), new DoctorRating(doctor.RatingSum, doctor.RatingCount), doctor.RankScore))];
    }

    public Task SaveAsync(IReadOnlyDictionary<string, double> scores, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return _doctors.BulkWriteAsync(
            session.ForWrite(),
            scores.Select(score => new UpdateOneModel<DoctorDocument>(
                Builders<DoctorDocument>.Filter.Eq(doctor => doctor.Id, ObjectId.Parse(score.Key)),
                Builders<DoctorDocument>.Update.Set(doctor => doctor.RankScore, score.Value).Set(doctor => doctor.UpdatedAt, now))),
            cancellationToken: cancellationToken);
    }
}
