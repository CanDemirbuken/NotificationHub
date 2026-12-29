using NotificationHub.Core.Contracts;

namespace NotificationHub.Core.Interfaces;

public interface INotificationProcessingService
{
    Task ProcessAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}
