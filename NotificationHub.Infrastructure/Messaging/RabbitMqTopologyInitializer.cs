using RabbitMQ.Client;

namespace NotificationHub.Infrastructure.Messaging;

public class RabbitMqTopologyInitializer
{
    public async Task InitializeAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(
            exchange: RabbitMqTopology.ExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await QueueDeclareAsync(channel, RabbitMqTopology.EmailQueue, cancellationToken);
        await QueueDeclareAsync(channel, RabbitMqTopology.SmsQueue, cancellationToken);
        await QueueDeclareAsync(channel, RabbitMqTopology.PushQueue, cancellationToken);

        await QueueBindAsync(channel, RabbitMqTopology.EmailQueue, RabbitMqTopology.EmailRoutingKey, cancellationToken);
        await QueueBindAsync(channel, RabbitMqTopology.SmsQueue, RabbitMqTopology.SmsRoutingKey, cancellationToken);
        await QueueBindAsync(channel, RabbitMqTopology.PushQueue, RabbitMqTopology.PushRoutingKey, cancellationToken);
    }

    #region Queue Declare Helper
    private async Task QueueDeclareAsync(IChannel channel, string queueName, CancellationToken cancellationToken)
    {
        await channel.QueueDeclareAsync(
            queue: queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken
        );
    }
    #endregion Queue Declare Helper

    #region Queue Bind Helper
    private async Task QueueBindAsync(IChannel channel, string queueName, string routingKey, CancellationToken cancellationToken)
    {
        await channel.QueueBindAsync(
            queue: queueName,
            exchange: RabbitMqTopology.ExchangeName,
            routingKey: routingKey,
            arguments: null,
            cancellationToken: cancellationToken
        );
    }
    #endregion Queue Bind Helper
}