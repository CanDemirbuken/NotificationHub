namespace NotificationHub.Core.Policies;

public static class NotificationRetryPolicy
{
    public const int MaximumRetryCount = 3;

    public static bool CanRetry(int retryCount)
    {
        return retryCount >= 0 && retryCount < MaximumRetryCount;
    }
}