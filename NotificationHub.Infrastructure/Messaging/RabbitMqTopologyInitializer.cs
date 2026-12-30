using RabbitMQ.Client;

namespace NotificationHub.Infrastructure.Messaging;

public class RabbitMqTopologyInitializer
{
    public async Task InitializeAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        // Exchanges
        await DeclareExchangeAsync(channel, RabbitMqTopology.ExchangeName, cancellationToken);
        await DeclareExchangeAsync(channel, RabbitMqTopology.RetryExchangeName, cancellationToken);
        await DeclareExchangeAsync(channel, RabbitMqTopology.DeadLetterExchangeName, cancellationToken);

        // Dead Letter Queues
        await DeclareDeadLetterQueueAsync(channel, RabbitMqTopology.EmailDeadLetterQueue, cancellationToken);
        await DeclareDeadLetterQueueAsync(channel, RabbitMqTopology.SmsDeadLetterQueue, cancellationToken);
        await DeclareDeadLetterQueueAsync(channel, RabbitMqTopology.PushDeadLetterQueue, cancellationToken);

        // Main Queues
        await DeclareMainQueueAsync(channel, RabbitMqTopology.EmailQueue, RabbitMqTopology.EmailRoutingKey, cancellationToken);
        await DeclareMainQueueAsync(channel, RabbitMqTopology.SmsQueue, RabbitMqTopology.SmsRoutingKey, cancellationToken);
        await DeclareMainQueueAsync(channel, RabbitMqTopology.PushQueue, RabbitMqTopology.PushRoutingKey, cancellationToken);

        // Email Retry Queues
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.EmailRetry10sQueue, RabbitMqTopology.EmailRoutingKey, RabbitMqTopology.Retry10sTtl, cancellationToken);
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.EmailRetry30sQueue, RabbitMqTopology.EmailRoutingKey, RabbitMqTopology.Retry30sTtl, cancellationToken);
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.EmailRetry60sQueue, RabbitMqTopology.EmailRoutingKey, RabbitMqTopology.Retry60sTtl, cancellationToken);

        // SMS Retry Queues
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.SmsRetry10sQueue, RabbitMqTopology.SmsRoutingKey, RabbitMqTopology.Retry10sTtl, cancellationToken);
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.SmsRetry30sQueue, RabbitMqTopology.SmsRoutingKey, RabbitMqTopology.Retry30sTtl, cancellationToken);
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.SmsRetry60sQueue, RabbitMqTopology.SmsRoutingKey, RabbitMqTopology.Retry60sTtl, cancellationToken);

        // Push Retry Queues
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.PushRetry10sQueue, RabbitMqTopology.PushRoutingKey, RabbitMqTopology.Retry10sTtl, cancellationToken);
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.PushRetry30sQueue, RabbitMqTopology.PushRoutingKey, RabbitMqTopology.Retry30sTtl, cancellationToken);
        await DeclareRetryQueueAsync(channel, RabbitMqTopology.PushRetry60sQueue, RabbitMqTopology.PushRoutingKey, RabbitMqTopology.Retry60sTtl, cancellationToken);

        // Dead Letter Queue Bindings
        await BindQueueAsync(channel, RabbitMqTopology.EmailDeadLetterQueue, RabbitMqTopology.DeadLetterExchangeName, RabbitMqTopology.EmailRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.SmsDeadLetterQueue, RabbitMqTopology.DeadLetterExchangeName, RabbitMqTopology.SmsRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.PushDeadLetterQueue, RabbitMqTopology.DeadLetterExchangeName, RabbitMqTopology.PushRoutingKey, cancellationToken);

        // Main Queue Bindings
        await BindQueueAsync(channel, RabbitMqTopology.EmailQueue, RabbitMqTopology.ExchangeName, RabbitMqTopology.EmailRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.SmsQueue, RabbitMqTopology.ExchangeName, RabbitMqTopology.SmsRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.PushQueue, RabbitMqTopology.ExchangeName, RabbitMqTopology.PushRoutingKey, cancellationToken);

        // Email Retry Queue Bindings
        await BindQueueAsync(channel, RabbitMqTopology.EmailRetry10sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.EmailRetry10sRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.EmailRetry30sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.EmailRetry30sRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.EmailRetry60sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.EmailRetry60sRoutingKey, cancellationToken);

        // SMS Retry Queue Bindings
        await BindQueueAsync(channel, RabbitMqTopology.SmsRetry10sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.SmsRetry10sRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.SmsRetry30sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.SmsRetry30sRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.SmsRetry60sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.SmsRetry60sRoutingKey, cancellationToken);

        // Push Retry Queue Bindings
        await BindQueueAsync(channel, RabbitMqTopology.PushRetry10sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.PushRetry10sRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.PushRetry30sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.PushRetry30sRoutingKey, cancellationToken);
        await BindQueueAsync(channel, RabbitMqTopology.PushRetry60sQueue, RabbitMqTopology.RetryExchangeName, RabbitMqTopology.PushRetry60sRoutingKey, cancellationToken);
    }

    #region Exchange Declare Helper
    private async Task DeclareExchangeAsync(IChannel channel, string exchangeName, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            exchange: exchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken
        );
    }
    #endregion Exchange Declare Helper

    #region Main Queue Declare Helper
    private async Task DeclareMainQueueAsync(IChannel channel, string queueName, string routingKey, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = RabbitMqTopology.DeadLetterExchangeName,
            ["x-dead-letter-routing-key"] = routingKey
        };

        await DeclareQueueAsync(channel, queueName, arguments, cancellationToken);
    }
    #endregion Main Queue Declare Helper

    #region Retry Queue Declare Helper
    private async Task DeclareRetryQueueAsync(IChannel channel, string queueName, string routingKey, int ttl, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["x-message-ttl"] = ttl,
            ["x-dead-letter-exchange"] = RabbitMqTopology.ExchangeName,
            ["x-dead-letter-routing-key"] = routingKey
        };

        await DeclareQueueAsync(channel, queueName, arguments, cancellationToken);
    }
    #endregion Retry Queue Declare Helper

    #region Dead Letter Queue Declare Helper
    private async Task DeclareDeadLetterQueueAsync(IChannel channel, string queueName, CancellationToken cancellationToken)
    {
        await DeclareQueueAsync(channel, queueName, null, cancellationToken);
    }
    #endregion Dead Letter Queue Declare Helper

    #region Queue Declare Helper
    private async Task DeclareQueueAsync(IChannel channel, string queueName, IDictionary<string, object?>? arguments, CancellationToken cancellationToken)
    {
        await channel.QueueDeclareAsync(
            queue: queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: arguments,
            cancellationToken: cancellationToken
        );
    }
    #endregion Queue Declare Helper

    #region Queue Bind Helper
    private async Task BindQueueAsync(IChannel channel, string queueName, string exchangeName, string routingKey, CancellationToken cancellationToken)
    {
        await channel.QueueBindAsync(
            queue: queueName,
            exchange: exchangeName,
            routingKey: routingKey,
            arguments: null,
            cancellationToken: cancellationToken
        );
    }
    #endregion Queue Bind Helper
}