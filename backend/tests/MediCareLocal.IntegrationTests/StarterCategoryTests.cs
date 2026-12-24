using MediCareLocal.Infrastructure.Mongo.Migrations;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests;

public sealed class StarterCategoryTests(SharedDependencies shared) : IAsyncLifetime
{
    private readonly TestDatabase _database = new(shared);
    private readonly StarterCategories _migration = new(TimeProvider.System);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => new(_migration.RunAsync(_database.Mongo, Cancel));

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Starters_HaveEnglishHindiAndBengaliTexts()
    {
        var categories = await _database.All("categories");

        Assert.Equal(10, categories.Count);
        Assert.All(categories, category =>
        {
            Assert.True(category["active"].AsBoolean);
            Assert.True(category["parentId"].IsBsonNull);
            foreach (var text in new[] { category["name"].AsBsonDocument, category["description"].AsBsonDocument })
            {
                Assert.Equal(["en", "hi", "bn"], text.Names);
                Assert.Matches(@"\A[A-Za-z,' ]+\z", text["en"].AsString);
                Assert.Matches(@"\A[\p{IsDevanagari}, ]+\z", text["hi"].AsString);
                Assert.Matches(@"\A[\p{IsBengali}, ]+\z", text["bn"].AsString);
            }
        });
    }

    [Fact]
    public async Task Starters_AreAudited()
    {
        var ids = (await _database.All("categories")).Select(category => category["_id"]);
        var audited = await _database.All("auditLogs");

        Assert.Equal(ids, audited.Select(entry => entry["entityId"]));
        Assert.All(audited, entry => Assert.Equal("SYSTEM", entry["actorType"]));
    }

    [Fact]
    public async Task Starters_WhenTheMigrationRunsAgain_AreNotAddedOrChanged()
    {
        await _database.Collection("categories").UpdateOneAsync(
            category => category["sortOrder"] == 10, Builders<BsonDocument>.Update.Set("active", false), cancellationToken: Cancel);
        var before = await _database.All("categories");

        await _migration.RunAsync(_database.Mongo, Cancel);

        Assert.Equal(before, await _database.All("categories"));
    }
}
