namespace NotificationHub.Infrastructure.Messaging;

public static class RabbitMqTopology
{
    public const string ExchangeName = "notification.exchange";

    public const string EmailQueue = "email.queue";
    public const string SmsQueue = "sms.queue";
    public const string PushQueue = "push.queue";

    public const string EmailRoutingKey = "email";
    public const string SmsRoutingKey = "sms";
    public const string PushRoutingKey = "push";
}