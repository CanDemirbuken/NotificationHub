using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Interfaces;
using RabbitMQ.Client;
using System.Text.Json;

namespace NotificationHub.Infrastructure.Messaging;

public sealed class RabbitMqNotificationPublisher(IRabbitMqConnectionManager rabbitMqConnectionManager, ILogger<RabbitMqNotificationPublisher> logger) : INotificationPublisher
{
    public async Task PublishAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        var routingKey = GetRoutingKey(message.Type);
        var body = JsonSerializer.SerializeToUtf8Bytes(message);

        await using var channel = await rabbitMqConnectionManager.CreateChannelAsync(cancellationToken);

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
            exchange: RabbitMqTopology.ExchangeName,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken
        );

        logger.LogInformation(
            "Publish operation completed. NotificationId: {NotificationId}, NotificationType: {NotificationType}, RetryCycle: {RetryCycle}, RetryCount: {RetryCount}, RoutingKey: {RoutingKey}.",
            message.NotificationId,
            message.Type,
            message.RetryCycle,
            message.RetryCount,
            routingKey
        );
    }

    #region Routing Key Helper
    private static string GetRoutingKey(NotificationType type)
    {
        return type switch
        {
            NotificationType.Email => RabbitMqTopology.EmailRoutingKey,
            NotificationType.Sms => RabbitMqTopology.SmsRoutingKey,
            NotificationType.Push => RabbitMqTopology.PushRoutingKey,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type,
                "Unsupported notification type.")
        };
    }
    #endregion Routing Key Helper
}