using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotificationHub.Infrastructure.Configurations;
using RabbitMQ.Client;

namespace NotificationHub.Infrastructure.Messaging;

public sealed class RabbitMqConnectionManager(IOptions<RabbitMqSettings> options, ILogger<RabbitMqConnectionManager> logger) : IRabbitMqConnectionManager, IAsyncDisposable
{
    private readonly SemaphoreSlim _semaphoreSlim = new(1, 1);
    private readonly ConnectionFactory _connectionFactory = new()
    {
        HostName = options.Value.HostName,
        Port = options.Value.Port,
        UserName = options.Value.UserName,
        Password = options.Value.Password,
        VirtualHost = options.Value.VirtualHost,
        AutomaticRecoveryEnabled = true,
        TopologyRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
    };
    private IConnection? _connection;

    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_connection?.IsOpen == true)
            return _connection;

        await _semaphoreSlim.WaitAsync(cancellationToken);

        try
        {
            if (_connection?.IsOpen == true)
                return _connection;

            if (_connection is not null)
            {
                throw new InvalidOperationException(
                    "RabbitMQ connection is currently unavailable.");
            }

            _connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            logger.LogInformation("RabbitMQ connection established.");

            return _connection;
        }
        finally
        {
            _semaphoreSlim.Release();
        }
    }

    public async Task<IChannel> CreateChannelAsync(CancellationToken cancellationToken = default)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        return await connection.CreateChannelAsync(cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                logger.LogInformation("RabbitMQ connection disposed.");
            }
        }
        finally
        {
            _semaphoreSlim.Dispose();
        }
    }
}