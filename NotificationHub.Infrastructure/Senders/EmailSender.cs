using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Interfaces;

namespace NotificationHub.Infrastructure.Senders;

public sealed class EmailSender(ILogger<EmailSender> logger) : INotificationSender
{
    public NotificationType Type => NotificationType.Email;

    public async Task SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Simulating email delivery for notification {NotificationId}.",
            message.NotificationId);

        await Task.Delay(1000, cancellationToken);

        logger.LogInformation(
            "Email delivery simulation completed for notification {NotificationId}.",
            message.NotificationId);
    }
}