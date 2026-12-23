using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace NewsAggregator.Infrastructure.Messaging;

public sealed class RabbitMqConnection(IOptions<RabbitMqOptions> _options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IChannel> CreateChannelAsync(
        CreateChannelOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var connection = await GetConnectionAsync(cancellationToken);

        return await connection.CreateChannelAsync(options, cancellationToken);
    }

    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _lock.WaitAsync(cancellationToken);

        try
        {
            if (_connection is not null)
            {
                return _connection;
            }

            var settings = _options.Value;

            var factory = new ConnectionFactory
            {
                HostName = settings.HostName,
                Port = settings.Port,
                UserName = settings.UserName,
                Password = settings.Password
            };

            var connection = await factory.CreateConnectionAsync(cancellationToken);

            await using (var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken))
            {
                await RabbitMqTopology.DeclareAsync(channel, cancellationToken);
            }

            _connection = connection;

            return connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }
}