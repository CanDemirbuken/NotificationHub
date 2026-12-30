using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Entities;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;
using NotificationHub.Core.Policies;
using NotificationHub.Infrastructure.Persistence;

namespace NotificationHub.Infrastructure.Services;

public sealed class NotificationProcessingService(NotificationDbContext context, IEnumerable<INotificationSender> senders, ILogger<NotificationProcessingService> logger) : INotificationProcessingService
{
    public async Task<NotificationProcessingResult> ProcessAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        var notification = await context.Notifications
            .FirstOrDefaultAsync(n => n.Id == message.NotificationId, cancellationToken);

        if (notification is null)
        {
            logger.LogWarning("Notification with ID {NotificationId} not found.", message.NotificationId);

            throw new InvalidNotificationMessageException("Notification not found.");
        }

        if (notification.Type != message.Type)
        {
            throw new InvalidNotificationMessageException("Notification type mismatch.");
        }

        if (message.RetryCycle < notification.CurrentRetryCycle)
        {
            logger.LogInformation(
                "Skipping outdated notification message. NotificationId: {NotificationId}, MessageRetryCycle: {MessageRetryCycle}, CurrentRetryCycle: {CurrentRetryCycle}.",
                message.NotificationId,
                message.RetryCycle,
                notification.CurrentRetryCycle);

            return new NotificationProcessingResult
            {
                Outcome = NotificationProcessingOutcome.AlreadyProcessed
            };
        }

        if (message.RetryCycle > notification.CurrentRetryCycle)
        {
            logger.LogWarning(
                "Invalid retry cycle for notification {NotificationId}. MessageRetryCycle: {MessageRetryCycle}, CurrentRetryCycle: {CurrentRetryCycle}.",
                message.NotificationId,
                message.RetryCycle,
                notification.CurrentRetryCycle);

            throw new InvalidNotificationMessageException("Notification retry cycle mismatch.");
        }

        if (notification.Status == NotificationStatus.Succeeded)
        {
            logger.LogWarning(
                "Notification with ID {NotificationId} has already succeeded.",
                message.NotificationId);

            return new NotificationProcessingResult
            {
                Outcome = NotificationProcessingOutcome.AlreadyProcessed
            };
        }

        var notificationSender = senders.SingleOrDefault(s => s.Type == message.Type);

        if (notificationSender is null)
        {
            logger.LogWarning(
                "No sender found for notification type {NotificationType}.",
                message.Type);

            throw new InvalidOperationException("No sender found for the specified notification type.");
        }

        var notificationAttempt = await context.NotificationAttempts
            .SingleOrDefaultAsync(na =>
                na.NotificationId == message.NotificationId &&
                na.RetryCycle == message.RetryCycle &&
                na.RetryCount == message.RetryCount,
                cancellationToken);

        if (notificationAttempt is null)
        {
            notificationAttempt = new NotificationAttempt
            {
                NotificationId = message.NotificationId,
                RetryCycle = message.RetryCycle,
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
            var isSuccessful = notificationAttempt.IsSuccessful.Value;

            logger.LogWarning(
                "Notification attempt has already been processed. NotificationId: {NotificationId}, RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
                message.NotificationId,
                message.RetryCycle,
                message.RetryCount);

            if (isSuccessful)
            {
                return new NotificationProcessingResult
                {
                    Outcome = NotificationProcessingOutcome.AlreadyProcessed
                };
            }

            var hasNewerAttempt = await context.NotificationAttempts
                .AnyAsync(na =>
                    na.NotificationId == message.NotificationId &&
                    na.RetryCycle == message.RetryCycle &&
                    na.RetryCount > message.RetryCount,
                    cancellationToken);

            if (hasNewerAttempt)
            {
                logger.LogInformation(
                    "Skipping outdated attempt because a newer attempt already exists. NotificationId: {NotificationId}, RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
                    message.NotificationId,
                    message.RetryCycle,
                    message.RetryCount);

                return new NotificationProcessingResult
                {
                    Outcome = NotificationProcessingOutcome.AlreadyProcessed
                };
            }

            return new NotificationProcessingResult
            {
                ErrorMessage = notificationAttempt.ErrorMessage,
                Outcome = notification.Status switch
                {
                    NotificationStatus.Retrying => NotificationProcessingOutcome.RetryRequired,
                    NotificationStatus.Failed => NotificationProcessingOutcome.Failed,
                    _ => throw new InvalidOperationException("Unexpected notification status for a failed attempt.")
                }
            };
        }

        notification.Status = NotificationStatus.Processing;

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Processing notification {NotificationId} using sender {SenderType}. RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
            message.NotificationId,
            message.Type,
            message.RetryCycle,
            message.RetryCount);

        var processingResult = new NotificationProcessingResult();

        try
        {
            await notificationSender.SendAsync(message, cancellationToken);

            notification.Status = NotificationStatus.Succeeded;
            notificationAttempt.IsSuccessful = true;
            notificationAttempt.ErrorMessage = null;

            processingResult.Outcome = NotificationProcessingOutcome.Succeeded;
            processingResult.ErrorMessage = null;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TransientNotificationException ex)
        {
            var canRetry = NotificationRetryPolicy.CanRetry(notificationAttempt.RetryCount);

            notificationAttempt.IsSuccessful = false;
            notificationAttempt.ErrorMessage = ex.Message;
            processingResult.ErrorMessage = ex.Message;

            if (canRetry)
            {
                notification.Status = NotificationStatus.Retrying;
                processingResult.Outcome = NotificationProcessingOutcome.RetryRequired;

                logger.LogWarning(
                    ex,
                    "Transient error occurred while sending notification {NotificationId}. RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
                    message.NotificationId,
                    message.RetryCycle,
                    message.RetryCount);
            }
            else
            {
                notification.Status = NotificationStatus.Failed;
                processingResult.Outcome = NotificationProcessingOutcome.Failed;

                logger.LogError(
                    ex,
                    "Maximum retry attempts reached for notification {NotificationId}. RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
                    message.NotificationId,
                    message.RetryCycle,
                    message.RetryCount);
            }
        }
        catch (PermanentNotificationException ex)
        {
            notification.Status = NotificationStatus.Failed;
            notificationAttempt.IsSuccessful = false;
            notificationAttempt.ErrorMessage = ex.Message;

            processingResult.Outcome = NotificationProcessingOutcome.Failed;
            processingResult.ErrorMessage = ex.Message;

            logger.LogError(
                ex,
                "Permanent error occurred while sending notification {NotificationId}. RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
                message.NotificationId,
                message.RetryCycle,
                message.RetryCount);
        }
        catch (Exception ex)
        {
            notification.Status = NotificationStatus.Failed;
            notificationAttempt.IsSuccessful = false;
            notificationAttempt.ErrorMessage = ex.Message;

            processingResult.Outcome = NotificationProcessingOutcome.Failed;
            processingResult.ErrorMessage = ex.Message;

            logger.LogError(
                ex,
                "Unexpected error occurred while sending notification {NotificationId}. RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
                message.NotificationId,
                message.RetryCycle,
                message.RetryCount);
        }

        notificationAttempt.CompletedAt = DateTime.UtcNow;
        notificationAttempt.CompletedBy = Environment.MachineName;

        using var persistenceTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        await context.SaveChangesAsync(persistenceTokenSource.Token);

        logger.LogInformation(
            "Notification {NotificationId} processing completed with status {Status}. RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
            message.NotificationId,
            notification.Status,
            message.RetryCycle,
            message.RetryCount);

        return processingResult;
    }
}