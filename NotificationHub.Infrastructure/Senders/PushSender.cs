using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;

namespace NotificationHub.Infrastructure.Senders;

public sealed class PushSender(ILogger<PushSender> logger, IHostEnvironment environment) : INotificationSender
{
    public NotificationType Type => NotificationType.Push;

    public async Task SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Simulating push delivery for notification {NotificationId}.",
            message.NotificationId);

        await Task.Delay(250, cancellationToken);

        if (environment.IsDevelopment())
            SimulateFailure(message);

        logger.LogInformation(
            "Push delivery simulation completed for notification {NotificationId}.",
            message.NotificationId);
    }

    private static void SimulateFailure(NotificationMessage message)
    {
        switch (message.Recipient.ToLowerInvariant())
        {
            case "retry-once" when message.RetryCount < 1:
            case "retry-twice" when message.RetryCount < 2:
            case "transient":
                throw new TransientNotificationException(
                    "Simulated transient push delivery failure.");

            case "permanent":
            case "manual-retry" when message.RetryCycle == 0:
                throw new PermanentNotificationException(
                    "Simulated permanent push delivery failure.");

            case "unexpected":
                throw new InvalidOperationException(
                    "Simulated unexpected push delivery failure.");
        }
    }
}