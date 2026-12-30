using NotificationHub.Core.Contracts;

namespace NotificationHub.Core.Interfaces;

public interface INotificationProcessingService
{
    Task<NotificationProcessingResult> ProcessAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}
