using MediCareLocal.Domain;
using MediCareLocal.Infrastructure.Mongo;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace MediCareLocal.UnitTests.Mongo;

public enum VisitStatus
{
    Done,
    InProgress,
}

public sealed class MongoConventionsTests
{
    [Fact]
    public void Enums_AreStoredAsUpperSnakeCase_AlsoInListsAndWhenOptional()
    {
        MongoConventions.Register();
        var visit = new Visit { Status = VisitStatus.InProgress, Before = VisitStatus.Done, History = [VisitStatus.InProgress] };

        var stored = visit.ToBsonDocument();
        var read = BsonSerializer.Deserialize<Visit>(stored);

        Assert.Equal(
            new BsonDocument { ["status"] = "IN_PROGRESS", ["before"] = "DONE", ["after"] = BsonNull.Value, ["history"] = new BsonArray { "IN_PROGRESS" } },
            stored);
        Assert.Equal(VisitStatus.InProgress, read.Status);
        Assert.Equal([VisitStatus.InProgress], read.History);
        Assert.Null(read.After);
    }

    [Fact]
    public void Languages_AreStoredAsLowercaseText()
    {
        MongoConventions.Register();

        var stored = new Reader { Locale = Locale.Bn }.ToBsonDocument();

        Assert.Equal(new BsonDocument("locale", "bn"), stored);
        Assert.Equal(Locale.Bn, BsonSerializer.Deserialize<Reader>(stored).Locale);
    }

    public sealed class Reader
    {
        public Locale Locale { get; init; }
    }

    public sealed class Visit
    {
        public VisitStatus Status { get; init; }

        public VisitStatus? Before { get; init; }

        public VisitStatus? After { get; init; }

        public IReadOnlyList<VisitStatus> History { get; init; } = [];
    }
}
