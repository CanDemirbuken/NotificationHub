using RabbitMQ.Client;

namespace NotificationHub.Infrastructure.Messaging;

public interface IRabbitMqConnectionManager
{
    Task<IConnection> GetConnectionAsync(
        CancellationToken cancellationToken = default);

    Task<IChannel> CreateChannelAsync(
        CancellationToken cancellationToken = default);
}