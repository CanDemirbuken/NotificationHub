using NotificationHub.Core.Contracts;

namespace NotificationHub.Core.Interfaces;

public interface INotificationPublisher
{
    Task PublishAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}