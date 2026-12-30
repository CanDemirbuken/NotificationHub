using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.DTOs.Requests;
using NotificationHub.Core.DTOs.Responses;
using NotificationHub.Core.Entities;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;
using NotificationHub.Infrastructure.Persistence;
using System.ComponentModel.DataAnnotations;

namespace NotificationHub.Infrastructure.Services;

public sealed class NotificationService(NotificationDbContext context, INotificationPublisher publisher, ILogger<NotificationService> logger) : INotificationService
{
    public async Task<CreateNotificationResponse> CreateAsync(CreateNotificationRequest request, CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            Type = request.Type,
            Recipient = request.Recipient,
            Subject = request.Subject,
            Content = request.Content,
            Status = NotificationStatus.Pending,
            CurrentRetryCycle = 0,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "NotificationHub.API"
        };

        context.Notifications.Add(notification);

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Notification {NotificationId} created with status {Status}. RetryCycle: {RetryCycle}.",
            notification.Id,
            notification.Status,
            notification.CurrentRetryCycle);

        var notificationMessage = new NotificationMessage
        {
            NotificationId = notification.Id,
            Type = notification.Type,
            Recipient = notification.Recipient,
            Subject = notification.Subject,
            Content = notification.Content,
            RetryCycle = notification.CurrentRetryCycle,
            RetryCount = 0
        };

        using var publishTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        await publisher.PublishAsync(
            notificationMessage,
            publishTokenSource.Token);

        await context.Notifications
            .Where(n =>
                n.Id == notification.Id &&
                n.CurrentRetryCycle == notificationMessage.RetryCycle &&
                n.Status == NotificationStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.Status, NotificationStatus.Queued),
                publishTokenSource.Token);

        var response = await context.Notifications
            .AsNoTracking()
            .Where(n => n.Id == notification.Id)
            .Select(n => new CreateNotificationResponse
            {
                Id = n.Id,
                Status = n.Status,
                CurrentRetryCycle = n.CurrentRetryCycle,
                CreatedAt = n.CreatedAt
            })
            .SingleAsync(cancellationToken);

        logger.LogInformation(
            "Notification creation completed. NotificationId: {NotificationId}, Status: {Status}, RetryCycle: {RetryCycle}.",
            response.Id,
            response.Status,
            response.CurrentRetryCycle);

        return response;
    }

    public async Task<List<NotificationResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var notifications = await context.Notifications
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationResponse
            {
                Id = n.Id,
                Type = n.Type,
                Recipient = n.Recipient,
                Subject = n.Subject,
                Status = n.Status,
                CurrentRetryCycle = n.CurrentRetryCycle,
                CreatedAt = n.CreatedAt,
                CreatedBy = n.CreatedBy
            })
            .ToListAsync(cancellationToken);

        return notifications;
    }

    public async Task<NotificationDetailResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Notifications
            .AsNoTracking()
            .Where(n => n.Id == id)
            .Select(n => new NotificationDetailResponse
            {
                Id = n.Id,
                Type = n.Type,
                Recipient = n.Recipient,
                Subject = n.Subject,
                Content = n.Content,
                Status = n.Status,
                CurrentRetryCycle = n.CurrentRetryCycle,
                CreatedAt = n.CreatedAt,
                CreatedBy = n.CreatedBy,
                Attempts = n.Attempts
                    .OrderBy(a => a.RetryCycle)
                    .ThenBy(a => a.RetryCount)
                    .Select(a => new NotificationAttemptResponse
                    {
                        Id = a.Id,
                        RetryCycle = a.RetryCycle,
                        RetryCount = a.RetryCount,
                        IsSuccessful = a.IsSuccessful,
                        StartedAt = a.StartedAt,
                        CompletedAt = a.CompletedAt,
                        CompletedBy = a.CompletedBy,
                        ErrorMessage = a.ErrorMessage
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CreateNotificationResponse?> RetryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var notification = await context.Notifications
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

        if (notification is null)
        {
            logger.LogWarning(
                "Manual retry requested for non-existing notification {NotificationId}.",
                id);

            return null;
        }

        if (notification.Status != NotificationStatus.Failed)
        {
            throw new NotificationRetryConflictException(
                "Only failed notifications can be retried.");
        }

        var nextRetryCycle = checked(notification.CurrentRetryCycle + 1);

        var affectedRows = await context.Notifications
            .Where(n =>
                n.Id == id &&
                n.Status == NotificationStatus.Failed &&
                n.CurrentRetryCycle == notification.CurrentRetryCycle)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.Status, NotificationStatus.Pending)
                .SetProperty(n => n.CurrentRetryCycle, nextRetryCycle),
                cancellationToken);

        if (affectedRows == 0)
        {
            logger.LogWarning(
                "Manual retry rejected because notification {NotificationId} has already changed.",
                id);

            throw new NotificationRetryConflictException(
                "Notification state has changed. Manual retry cannot be started.");
        }

        logger.LogInformation(
            "Manual retry cycle started. NotificationId: {NotificationId}, PreviousRetryCycle: {PreviousRetryCycle}, CurrentRetryCycle: {CurrentRetryCycle}.",
            id,
            notification.CurrentRetryCycle,
            nextRetryCycle);

        var notificationMessage = new NotificationMessage
        {
            NotificationId = notification.Id,
            Type = notification.Type,
            Recipient = notification.Recipient,
            Subject = notification.Subject,
            Content = notification.Content,
            RetryCycle = nextRetryCycle,
            RetryCount = 0
        };

        using var publishTokenSource =
            new CancellationTokenSource(TimeSpan.FromSeconds(10));

        try
        {
            await publisher.PublishAsync(
                notificationMessage,
                publishTokenSource.Token);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Manual retry publish failed. NotificationId: {NotificationId}, RetryCycle: {RetryCycle}.",
                id,
                nextRetryCycle);

            throw;
        }

        await context.Notifications
            .Where(n =>
                n.Id == id &&
                n.CurrentRetryCycle == nextRetryCycle &&
                n.Status == NotificationStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.Status, NotificationStatus.Queued),
                publishTokenSource.Token);

        var response = await context.Notifications
            .AsNoTracking()
            .Where(n => n.Id == id)
            .Select(n => new CreateNotificationResponse
            {
                Id = n.Id,
                Status = n.Status,
                CurrentRetryCycle = n.CurrentRetryCycle,
                CreatedAt = n.CreatedAt
            })
            .SingleAsync(cancellationToken);

        logger.LogInformation(
            "Manual retry operation completed. NotificationId: {NotificationId}, Status: {Status}, RetryCycle: {RetryCycle}.",
            response.Id,
            response.Status,
            response.CurrentRetryCycle);

        return response;
    }

    #region Validation
    private static void ValidateRequest(CreateNotificationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        switch (request.Type)
        {
            case NotificationType.Email:
                if (!new EmailAddressAttribute().IsValid(request.Recipient))
                    throw new ValidationException("Invalid email address.");
                break;

            case NotificationType.Sms:
                if (!new PhoneAttribute().IsValid(request.Recipient))
                    throw new ValidationException("Invalid phone number.");
                break;

            case NotificationType.Push:
                break;
        }
    }
    #endregion Validation
}