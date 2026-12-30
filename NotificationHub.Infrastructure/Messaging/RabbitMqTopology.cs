namespace NotificationHub.Infrastructure.Messaging;

public static class RabbitMqTopology
{
    // Exchanges
    public const string ExchangeName = "notification.exchange";
    public const string RetryExchangeName = "notification.retry.exchange";
    public const string DeadLetterExchangeName = "notification.deadletter.exchange";

    // Main Queues
    public const string EmailQueue = "email.queue";
    public const string SmsQueue = "sms.queue";
    public const string PushQueue = "push.queue";

    // Email Retry Queues
    public const string EmailRetry10sQueue = "email.retry.10s.queue";
    public const string EmailRetry30sQueue = "email.retry.30s.queue";
    public const string EmailRetry60sQueue = "email.retry.60s.queue";

    // SMS Retry Queues
    public const string SmsRetry10sQueue = "sms.retry.10s.queue";
    public const string SmsRetry30sQueue = "sms.retry.30s.queue";
    public const string SmsRetry60sQueue = "sms.retry.60s.queue";

    // Push Retry Queues
    public const string PushRetry10sQueue = "push.retry.10s.queue";
    public const string PushRetry30sQueue = "push.retry.30s.queue";
    public const string PushRetry60sQueue = "push.retry.60s.queue";

    // Dead Letter Queues
    public const string EmailDeadLetterQueue = "email.deadletter.queue";
    public const string SmsDeadLetterQueue = "sms.deadletter.queue";
    public const string PushDeadLetterQueue = "push.deadletter.queue";

    // Main Routing Keys
    public const string EmailRoutingKey = "email";
    public const string SmsRoutingKey = "sms";
    public const string PushRoutingKey = "push";

    // Email Retry Routing Keys
    public const string EmailRetry10sRoutingKey = "email.retry.10s";
    public const string EmailRetry30sRoutingKey = "email.retry.30s";
    public const string EmailRetry60sRoutingKey = "email.retry.60s";

    // SMS Retry Routing Keys
    public const string SmsRetry10sRoutingKey = "sms.retry.10s";
    public const string SmsRetry30sRoutingKey = "sms.retry.30s";
    public const string SmsRetry60sRoutingKey = "sms.retry.60s";

    // Push Retry Routing Keys
    public const string PushRetry10sRoutingKey = "push.retry.10s";
    public const string PushRetry30sRoutingKey = "push.retry.30s";
    public const string PushRetry60sRoutingKey = "push.retry.60s";

    // Retry Queue TTL (Milliseconds)
    public const int Retry10sTtl = 10_000;
    public const int Retry30sTtl = 30_000;
    public const int Retry60sTtl = 60_000;
}