using NotificationHub.Core.Enums;
using System.ComponentModel.DataAnnotations;

namespace NotificationHub.Core.DTOs.Requests;

public sealed class CreateNotificationRequest
{
    [Required]
    [EnumDataType(typeof(NotificationType))]
    public NotificationType Type { get; set; }

    [Required]
    [MaxLength(500)]
    public string Recipient { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? Subject { get; set; }

    [Required]
    public string Content { get; set; } = string.Empty;
}