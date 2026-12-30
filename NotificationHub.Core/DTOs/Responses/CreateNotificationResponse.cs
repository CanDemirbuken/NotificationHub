using NotificationHub.Core.Enums;

namespace NotificationHub.Core.DTOs.Responses;

public sealed class CreateNotificationResponse
{
    public Guid Id { get; set; }
    public NotificationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public int CurrentRetryCycle { get; set; }

}