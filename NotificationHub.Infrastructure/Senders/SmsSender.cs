using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;

namespace NotificationHub.Infrastructure.Senders;

public sealed class SmsSender(ILogger<SmsSender> logger, IHostEnvironment environment) : INotificationSender
{
    public NotificationType Type => NotificationType.Sms;

    public async Task SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Simulating SMS delivery for notification {NotificationId}.",
            message.NotificationId);

        await Task.Delay(500, cancellationToken);

        if (environment.IsDevelopment())
            SimulateFailure(message);

        logger.LogInformation(
            "SMS delivery simulation completed for notification {NotificationId}.",
            message.NotificationId);
    }

    private static void SimulateFailure(NotificationMessage message)
    {
        switch (message.Recipient)
        {
            case "+905550000001" when message.RetryCount < 1:
            case "+905550000002" when message.RetryCount < 2:
            case "+905550000003":
                throw new TransientNotificationException(
                    "Simulated transient SMS delivery failure.");

            case "+905550000004":
            case "+905550000006" when message.RetryCycle == 0:
                throw new PermanentNotificationException(
                    "Simulated permanent SMS delivery failure.");

            case "+905550000005":
                throw new InvalidOperationException(
                    "Simulated unexpected SMS delivery failure.");
        }
    }
}