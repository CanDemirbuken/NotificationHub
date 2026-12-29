using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Entities;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;
using NotificationHub.Infrastructure.Persistence;

namespace NotificationHub.Infrastructure.Services;

public sealed class NotificationProcessingService(NotificationDbContext context, IEnumerable<INotificationSender> senders, ILogger<NotificationProcessingService> logger) : INotificationProcessingService
{
    public async Task ProcessAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        var notification = await context.Notifications.FirstOrDefaultAsync(n => n.Id == message.NotificationId, cancellationToken);
        if (notification is null)
        {
            logger.LogWarning("Notification with ID {NotificationId} not found.", message.NotificationId);
            throw new InvalidNotificationMessageException("Notification not found.");
        }

        if (notification.Type != message.Type)
        {
            throw new InvalidNotificationMessageException("Notification type mismatch.");
        }

        if (notification.Status == NotificationStatus.Succeeded)
        {
            logger.LogWarning("Notification with ID {NotificationId} has already succeeded.", message.NotificationId);
            return;
        }

        var notificationSender = senders.SingleOrDefault(s => s.Type == message.Type);
        if (notificationSender is null)
        {
            logger.LogWarning("No sender found for notification type {NotificationType}.", message.Type);
            throw new InvalidOperationException("No sender found for the specified notification type.");
        }

        var notificationAttempt = await context.NotificationAttempts
            .SingleOrDefaultAsync(na => na.NotificationId == message.NotificationId && na.RetryCount == message.RetryCount, cancellationToken);

        if (notificationAttempt is null)
        {
            notificationAttempt = new NotificationAttempt
            {
                NotificationId = message.NotificationId,
                RetryCount = message.RetryCount,
                IsSuccessful = null,
                ErrorMessage = null,
                StartedAt = DateTime.UtcNow,
                CompletedAt = null,
                CompletedBy = null
            };

            context.NotificationAttempts.Add(notificationAttempt);
        }
        else if (notificationAttempt.IsSuccessful.HasValue)
        {
            logger.LogWarning("Notification attempt for notification ID {NotificationId} and retry count {RetryCount} has already been processed.", message.NotificationId, message.RetryCount);
            return;
        }

        notification.Status = NotificationStatus.Processing;

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Processing notification with ID {NotificationId} using sender {SenderType}.", message.NotificationId, message.Type);

        try
        {
            await notificationSender.SendAsync(message, cancellationToken);

            notification.Status = NotificationStatus.Succeeded;
            notificationAttempt.IsSuccessful = true;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            notification.Status = NotificationStatus.Failed;
            notificationAttempt.IsSuccessful = false;
            notificationAttempt.ErrorMessage = ex.Message;

            logger.LogError(ex, "Failed to send notification {NotificationId}.", message.NotificationId);
        }

        notificationAttempt.CompletedAt = DateTime.UtcNow;
        notificationAttempt.CompletedBy = Environment.MachineName;

        using var persistenceTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        await context.SaveChangesAsync(persistenceTokenSource.Token);

        logger.LogInformation("Notification {NotificationId} processing completed with status {Status}.", message.NotificationId, notification.Status);
    }
}