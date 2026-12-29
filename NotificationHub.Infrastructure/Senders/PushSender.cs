using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Interfaces;

namespace NotificationHub.Infrastructure.Senders;

public sealed class PushSender(ILogger<PushSender> logger) : INotificationSender
{
    public NotificationType Type => NotificationType.Push;

    public async Task SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Simulating Push notification delivery for notification {NotificationId}.",
            message.NotificationId);

        await Task.Delay(250, cancellationToken);

        logger.LogInformation(
            "Push notification delivery simulation completed for notification {NotificationId}.",
            message.NotificationId);
    }
}
