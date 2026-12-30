using NotificationHub.Core.Enums;

namespace NotificationHub.Core.Contracts;

public class NotificationProcessingResult
{
    public NotificationProcessingOutcome Outcome { get; set; }
    public string? ErrorMessage { get; set; }
}
