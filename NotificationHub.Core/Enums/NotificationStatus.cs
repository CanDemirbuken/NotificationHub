namespace NotificationHub.Core.Enums;

public enum NotificationStatus : byte
{
    Pending = 0,
    Queued = 1,
    Processing = 2,
    Succeeded = 3,
    Retrying = 4,
    Failed = 5
}