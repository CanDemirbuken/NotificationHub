using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Interfaces;

namespace NotificationHub.Infrastructure.Senders;

public sealed class SmsSender(ILogger<SmsSender> logger) : INotificationSender
{
    public NotificationType Type => NotificationType.Sms;

    public async Task SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Simulating SMS delivery for notification {NotificationId}.",
            message.NotificationId);

        await Task.Delay(500, cancellationToken);

        logger.LogInformation(
            "SMS delivery simulation completed for notification {NotificationId}.",
            message.NotificationId);
    }
}
