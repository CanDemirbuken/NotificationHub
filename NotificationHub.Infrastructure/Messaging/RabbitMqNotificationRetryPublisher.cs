using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Interfaces;
using RabbitMQ.Client;
using System.Text.Json;

namespace NotificationHub.Infrastructure.Messaging;

public sealed class RabbitMqNotificationRetryPublisher(IRabbitMqConnectionManager connectionManager, ILogger<RabbitMqNotificationRetryPublisher> logger) : INotificationRetryPublisher
{
    public async Task PublishAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        var routingKey = GetRoutingKey(message.Type, message.RetryCount);
        var body = JsonSerializer.SerializeToUtf8Bytes(message);

        await using var channel = await connectionManager.CreateChannelAsync(cancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            ContentEncoding = "utf-8",
            Persistent = true,
            MessageId = message.NotificationId.ToString(),
            Type = message.Type.ToString(),
            Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        };

        await channel.BasicPublishAsync(
            exchange: RabbitMqTopology.RetryExchangeName,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken
        );

        logger.LogInformation(
            "Retry publish operation completed. NotificationId: {NotificationId}, NotificationType: {NotificationType}, RetryCycle: {RetryCycle}, RetryCount: {RetryCount}, RoutingKey: {RoutingKey}.",
            message.NotificationId,
            message.Type,
            message.RetryCycle,
            message.RetryCount,
            routingKey
        );
    }

    #region Routing Key Helper
    private static string GetRoutingKey(NotificationType type, int retryCount)
    {
        return (type, retryCount) switch
        {
            (NotificationType.Email, 1) => RabbitMqTopology.EmailRetry10sRoutingKey,
            (NotificationType.Email, 2) => RabbitMqTopology.EmailRetry30sRoutingKey,
            (NotificationType.Email, 3) => RabbitMqTopology.EmailRetry60sRoutingKey,

            (NotificationType.Sms, 1) => RabbitMqTopology.SmsRetry10sRoutingKey,
            (NotificationType.Sms, 2) => RabbitMqTopology.SmsRetry30sRoutingKey,
            (NotificationType.Sms, 3) => RabbitMqTopology.SmsRetry60sRoutingKey,

            (NotificationType.Push, 1) => RabbitMqTopology.PushRetry10sRoutingKey,
            (NotificationType.Push, 2) => RabbitMqTopology.PushRetry30sRoutingKey,
            (NotificationType.Push, 3) => RabbitMqTopology.PushRetry60sRoutingKey,

            _ when !Enum.IsDefined(type) => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported notification type."),
            _ => throw new ArgumentOutOfRangeException(nameof(retryCount), retryCount, "Unsupported retry count.")
        };
    }
    #endregion Routing Key Helper
}