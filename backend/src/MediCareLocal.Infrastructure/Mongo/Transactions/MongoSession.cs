using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Transactions;

/// <summary>
/// The transaction of the current unit of work, for repositories. Every write uses
/// <see cref="ForWrite"/>, and every read that a write depends on uses <see cref="ForRead"/>.
/// </summary>
public sealed class MongoSession
{
    private IClientSessionHandle? _handle;

    internal bool IsActive => _handle is not null;

    internal bool HasWritten { get; private set; }

    public IClientSessionHandle ForRead() =>
        _handle ?? throw new InvalidOperationException("This needs a transaction. Call it inside IUnitOfWork.RunAsync.");

    public IClientSessionHandle ForWrite()
    {
        var handle = ForRead();
        HasWritten = true;
        return handle;
    }

    internal void Begin(IClientSessionHandle handle)
    {
        _handle = handle;
        HasWritten = false;
    }

    internal void End() => _handle = null;
}
