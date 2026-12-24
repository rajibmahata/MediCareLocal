using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>
/// The one RabbitMQ connection of this process, opened on first use.
/// A failed first attempt is not kept, so the next caller tries again.
/// After that, the client itself reconnects when the connection is lost.
/// </summary>
public sealed class RabbitConnection(IOptions<RabbitOptions> options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _opening = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync(CancellationToken cancellationToken)
    {
        if (_connection is { } existing)
        {
            return existing;
        }

        await _opening.WaitAsync(cancellationToken);
        try
        {
            return _connection ??= await new ConnectionFactory
            {
                Uri = new Uri(options.Value.Uri),
                AutomaticRecoveryEnabled = true,
            }.CreateConnectionAsync(cancellationToken);
        }
        finally
        {
            _opening.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _opening.Dispose();
    }
}
