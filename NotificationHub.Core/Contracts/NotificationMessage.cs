using NotificationHub.Core.Enums;

namespace NotificationHub.Core.Contracts;

public class NotificationMessage
{
    public Guid NotificationId { get; set; }
    public NotificationType Type { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Content { get; set; } = string.Empty;
    public int RetryCycle { get; set; }
    public int RetryCount { get; set; }
}