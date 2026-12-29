using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;

namespace NotificationHub.Core.Interfaces;

public interface INotificationSender
{
    NotificationType Type { get; }
    Task SendAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}