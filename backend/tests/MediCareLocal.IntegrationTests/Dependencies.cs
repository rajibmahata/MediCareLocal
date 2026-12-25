using DotNet.Testcontainers.Containers;
using MediCareLocal.IntegrationTests;
using Testcontainers.MongoDb;
using Testcontainers.RabbitMq;

[assembly: AssemblyFixture(typeof(SharedDependencies))]

namespace MediCareLocal.IntegrationTests;

/// <summary>A real MongoDB replica set and a real RabbitMQ, on the image versions of the local stack.</summary>
public class Dependencies : IAsyncLifetime
{
    // Every test has a database of its own, and MongoDB keeps the files of a dropped one open for 5 minutes. With
    // hundreds of tests it runs out of open files and stops, so here it lets go of them after seconds.
    // The data is in memory, because creating thousands of collections waits for the disk each time. On a slow disk
    // that takes so long that the migrations lose their lock.
    private readonly MongoDbContainer _mongo = new MongoDbBuilder("mongo:8.0").WithReplicaSet("rs0")
        .WithTmpfsMount("/data/db")
        .WithCommand("--setParameter", "minSnapshotHistoryWindowInSeconds=5", "--syncdelay", "5")
        .Build();

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();

    public IContainer Mongo => _mongo;

    public IContainer Rabbit => _rabbit;

    public Dictionary<string, string?> Settings => new()
    {
        ["Mongo:ConnectionString"] = _mongo.GetConnectionString(),
        ["Mongo:Database"] = "medicarelocal",
        ["Rabbit:Uri"] = _rabbit.GetConnectionString(),
        ["Messaging:Provider"] = "fake",
        ["App:PublicUrl"] = "https://app.example.com/",
        ["Jwt:SigningKey"] = "signing-key-that-only-the-tests-use",
        ["Fields:EncryptionKey"] = "field-key-that-only-the-tests-use",
        ["Certificates:Path"] = Path.Combine(Path.GetTempPath(), "medicarelocal-tests", "certificates"),
    };

    public async ValueTask InitializeAsync() => await Task.WhenAll(_mongo.StartAsync(), _rabbit.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await _mongo.DisposeAsync();
        await _rabbit.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

/// <summary>Shared by the tests that never stop a container.</summary>
public sealed class SharedDependencies : Dependencies;
