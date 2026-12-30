using NotificationHub.Core.Enums;

namespace NotificationHub.Core.DTOs.Responses;

public sealed class NotificationResponse
{
    public Guid Id { get; set; }
    public NotificationType Type { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public NotificationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public int CurrentRetryCycle { get; set; }
}