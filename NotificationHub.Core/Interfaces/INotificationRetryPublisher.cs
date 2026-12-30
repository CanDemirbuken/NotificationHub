using NotificationHub.Core.Contracts;

namespace NotificationHub.Core.Interfaces;

public interface INotificationRetryPublisher
{
    Task PublishAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}