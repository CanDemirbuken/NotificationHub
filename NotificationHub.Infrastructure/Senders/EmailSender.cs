using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;

namespace NotificationHub.Infrastructure.Senders;

public sealed class EmailSender(ILogger<EmailSender> logger, IHostEnvironment environment) : INotificationSender
{
    public NotificationType Type => NotificationType.Email;

    public async Task SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Simulating email delivery for notification {NotificationId}.",
            message.NotificationId);

        await Task.Delay(1000, cancellationToken);

        if (environment.IsDevelopment())
            SimulateFailure(message);

        logger.LogInformation(
            "Email delivery simulation completed for notification {NotificationId}.",
            message.NotificationId);
    }

    private static void SimulateFailure(NotificationMessage message)
    {
        switch (message.Recipient.ToLowerInvariant())
        {
            case "retry-once@example.com" when message.RetryCount < 1:
            case "retry-twice@example.com" when message.RetryCount < 2:
            case "transient@example.com":
                throw new TransientNotificationException(
                    "Simulated transient email delivery failure.");

            case "permanent@example.com":
            case "manual-retry@example.com" when message.RetryCycle == 0:
                throw new PermanentNotificationException(
                    "Simulated permanent email delivery failure.");

            case "unexpected@example.com":
                throw new InvalidOperationException(
                    "Simulated unexpected email delivery failure.");
        }
    }
}