using NotificationHub.Core.Enums;

namespace NotificationHub.Core.DTOs.Responses;

public sealed class NotificationDetailResponse
{
    public Guid Id { get; set; }
    public NotificationType Type { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Content { get; set; } = string.Empty;
    public NotificationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public List<NotificationAttemptResponse> Attempts { get; set; } = [];
    public int CurrentRetryCycle { get; set; }
}