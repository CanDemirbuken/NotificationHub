using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.DTOs.Requests;
using NotificationHub.Core.DTOs.Responses;
using NotificationHub.Core.Entities;
using NotificationHub.Core.Enums;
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
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "NotificationHub.API"
        };

        context.Notifications.Add(notification);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Notification {NotificationId} created with status {Status}.",
            notification.Id,
            notification.Status);

        var notificationMessage = new NotificationMessage
        {
            NotificationId = notification.Id,
            Type = notification.Type,
            Recipient = notification.Recipient,
            Subject = notification.Subject,
            Content = notification.Content,
            RetryCount = 0
        };

        await publisher.PublishAsync(
            notificationMessage,
            cancellationToken);

        await context.Notifications
            .Where(n => n.Id == notification.Id && n.Status == NotificationStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.Status, NotificationStatus.Queued),
                cancellationToken);

        var currentStatus = await context.Notifications
            .AsNoTracking()
            .Where(n => n.Id == notification.Id)
            .Select(n => n.Status)
            .SingleAsync(cancellationToken);

        logger.LogInformation("Notification {NotificationId} created with status {Status}.",
            notification.Id, currentStatus);

        return new CreateNotificationResponse
        {
            Id = notification.Id,
            Status = currentStatus,
            CreatedAt = notification.CreatedAt
        };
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
                CreatedAt = n.CreatedAt,
                CreatedBy = n.CreatedBy
            }).ToListAsync(cancellationToken);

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
                CreatedAt = n.CreatedAt,
                CreatedBy = n.CreatedBy,
                Attempts = n.Attempts
                    .OrderBy(a => a.RetryCount)
                    .Select(a => new NotificationAttemptResponse
                    {
                        Id = a.Id,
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
