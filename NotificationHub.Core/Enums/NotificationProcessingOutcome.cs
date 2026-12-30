namespace NotificationHub.Core.Enums;

public enum NotificationProcessingOutcome : byte
{
    Succeeded = 0,
    RetryRequired = 1,
    Failed = 2,
    AlreadyProcessed = 3,
}
