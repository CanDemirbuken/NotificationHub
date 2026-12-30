namespace NotificationHub.Core.DTOs.Responses;

public sealed class NotificationAttemptResponse
{
    public long Id { get; set; }
    public int RetryCount { get; set; }
    public bool? IsSuccessful { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CompletedBy { get; set; }
    public int RetryCycle { get; set; }
}