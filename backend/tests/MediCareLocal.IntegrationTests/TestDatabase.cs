using MediCareLocal.Application.Access;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests;

/// <summary>An empty database of its own, with the services that a process has.</summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    public TestDatabase(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        _services = new ServiceCollection()
            .AddLogging(logging => logging.ClearProviders())
            .AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddScoped<ICaller, TestCaller>()
            .BuildServiceProvider(validateScopes: true);
    }

    public IMongoDatabase Mongo => _services.GetRequiredService<IMongoDatabase>();

    public AsyncServiceScope NewScope() => _services.CreateAsyncScope();

    public IMongoCollection<BsonDocument> Collection(string name) => Mongo.GetCollection<BsonDocument>(name);

    public Task<List<BsonDocument>> All(string name) =>
        Collection(name).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        await Mongo.Client.DropDatabaseAsync(Mongo.DatabaseNamespace.DatabaseName);
        await _services.DisposeAsync();
    }

    public sealed class TestCaller : ICaller
    {
        public Actor Actor { get; } = new(ActorType.Staff, "65f0c0ffee65f0c0ffee65aa");

        public Tenant Tenant => Tenant.Platform;

        public string TraceId => "0af7651916cd43dd8448eb211c80319c";
    }
}
