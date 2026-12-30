namespace NotificationHub.Core.Entities;

public class NotificationAttempt
{
    public long Id { get; set; }
    public Guid NotificationId { get; set; }
    public int RetryCount { get; set; }
    public bool? IsSuccessful { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CompletedBy { get; set; }
    public Notification Notification { get; set; } = null!;
    public int RetryCycle { get; set; } = 0;
}