using NotificationHub.Infrastructure.Messaging;

namespace NotificationHub.Worker;

public sealed class NotificationWorker(IServiceProvider serviceProvider, ILogger<NotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var emailConsumer = ActivatorUtilities.CreateInstance<RabbitMqNotificationConsumer>(serviceProvider);
        await using var smsConsumer = ActivatorUtilities.CreateInstance<RabbitMqNotificationConsumer>(serviceProvider);
        await using var pushConsumer = ActivatorUtilities.CreateInstance<RabbitMqNotificationConsumer>(serviceProvider);

        try
        {
            await emailConsumer.StartAsync(RabbitMqTopology.EmailQueue, stoppingToken);
            await smsConsumer.StartAsync(RabbitMqTopology.SmsQueue, stoppingToken);
            await pushConsumer.StartAsync(RabbitMqTopology.PushQueue, stoppingToken);

            logger.LogInformation("All notification consumers started successfully.");

            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Notification worker shutdown requested.");
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Notification worker encountered an unexpected error.");

            throw;
        }
        finally
        {
            using var shutdownTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            await Task.WhenAll(
                emailConsumer.StopAsync(shutdownTokenSource.Token),
                smsConsumer.StopAsync(shutdownTokenSource.Token),
                pushConsumer.StopAsync(shutdownTokenSource.Token));

            logger.LogInformation("All notification consumers stopped.");
        }
    }
}