using NotificationHub.Core.Enums;

namespace NotificationHub.Core.Entities;

public class Notification
{
    public Guid Id { get; set; }
    public NotificationType Type { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Content { get; set; } = string.Empty;
    public NotificationStatus Status { get; set; } = NotificationStatus.Pending;
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public ICollection<NotificationAttempt> Attempts { get; set; } = new List<NotificationAttempt>();
    public int CurrentRetryCycle { get; set; } = 0;
}