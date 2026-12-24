using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Mongo;

internal static class BsonId
{
    /// <summary>Ids are ObjectId everywhere, apart from the keys of settings and counters.</summary>
    public static BsonValue From(string id) => ObjectId.TryParse(id, out var objectId) ? objectId : id;
}
