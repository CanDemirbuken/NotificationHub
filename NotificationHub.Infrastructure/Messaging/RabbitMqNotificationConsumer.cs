using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NotificationHub.Core.Contracts;
using NotificationHub.Core.Enums;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;
using NotificationHub.Core.Policies;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace NotificationHub.Infrastructure.Messaging;

public sealed class RabbitMqNotificationConsumer(IRabbitMqConnectionManager connectionManager, IServiceScopeFactory scopeFactory, ILogger<RabbitMqNotificationConsumer> logger, INotificationRetryPublisher notificationRetryPublisher) : IAsyncDisposable
{
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _processingLock = new(1, 1);

    private IChannel? _channel;
    private string? _consumerTag;
    private string? _queueName;
    private CancellationTokenSource? _processingCancellationTokenSource;

    private volatile bool _isStopping;
    private bool _isDisposed;

    public async Task StartAsync(string queueName, CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken);

        try
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_channel is not null)
                throw new InvalidOperationException("Consumer is already started.");

            ArgumentException.ThrowIfNullOrWhiteSpace(queueName);

            _queueName = queueName;
            _isStopping = false;
            _processingCancellationTokenSource = new CancellationTokenSource();

            try
            {
                var channel = await connectionManager.CreateChannelAsync(cancellationToken);
                _channel = channel;

                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: cancellationToken);

                var consumer = new AsyncEventingBasicConsumer(channel);

                consumer.ReceivedAsync += (sender, eventArgs) =>
                    OnMessageReceivedAsync(channel, queueName, eventArgs);

                _consumerTag = await channel.BasicConsumeAsync(
                    queue: queueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: cancellationToken);

                logger.LogInformation(
                    "RabbitMQ consumer started for queue {QueueName} with consumer tag {ConsumerTag}.",
                    queueName,
                    _consumerTag);
            }
            catch
            {
                _isStopping = true;

                await CleanupAsync();

                throw;
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken);

        try
        {
            await StopInternalAsync(cancellationToken);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lifecycleLock.WaitAsync();

        try
        {
            if (_isDisposed)
                return;

            _isDisposed = true;

            await StopInternalAsync(CancellationToken.None);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    private async Task StopInternalAsync(CancellationToken cancellationToken)
    {
        if (_channel is null)
            return;

        _isStopping = true;

        logger.LogInformation(
            "Stopping RabbitMQ consumer for queue {QueueName}.",
            _queueName);

        using var shutdownTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        shutdownTokenSource.CancelAfter(ShutdownTimeout);

        try
        {
            if (_channel.IsOpen && _consumerTag is not null)
            {
                await _channel.BasicCancelAsync(
                    consumerTag: _consumerTag,
                    cancellationToken: shutdownTokenSource.Token);
            }

            await _processingLock.WaitAsync(shutdownTokenSource.Token);

            _processingLock.Release();

            logger.LogInformation(
                "Active message processing completed for queue {QueueName}.",
                _queueName);
        }
        catch (OperationCanceledException)
            when (shutdownTokenSource.IsCancellationRequested)
        {
            logger.LogWarning(
                "Consumer shutdown deadline reached for queue {QueueName}.",
                _queueName);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Error occurred while stopping consumer for queue {QueueName}.",
                _queueName);
        }
        finally
        {
            await CleanupAsync();
        }
    }

    private async Task OnMessageReceivedAsync(IChannel channel, string queueName, BasicDeliverEventArgs eventArgs)
    {
        await _processingLock.WaitAsync();

        try
        {
            if (_isStopping || !ReferenceEquals(_channel, channel))
                return;

            var processingTokenSource = _processingCancellationTokenSource;

            if (processingTokenSource is null)
                return;

            using var linkedTokenSource = CancellationTokenSource.CreateLinkedTokenSource(
                eventArgs.CancellationToken,
                processingTokenSource.Token);

            var cancellationToken = linkedTokenSource.Token;

            var shouldDeadLetter = false;

            try
            {
                logger.LogInformation(
                    "Message received from queue {QueueName}. DeliveryTag: {DeliveryTag}, RoutingKey: {RoutingKey}.",
                    queueName,
                    eventArgs.DeliveryTag,
                    eventArgs.RoutingKey);

                var message = JsonSerializer.Deserialize<NotificationMessage>(eventArgs.Body.Span);

                ValidateMessage(message);

                logger.LogInformation(
                    "Notification received. NotificationId: {NotificationId}, Type: {NotificationType}, RetryCycle: {RetryCycle}, RetryCount: {RetryCount}.",
                    message.NotificationId,
                    message.Type,
                    message.RetryCycle,
                    message.RetryCount);

                await using var scope = scopeFactory.CreateAsyncScope();

                var processingService = scope.ServiceProvider
                    .GetRequiredService<INotificationProcessingService>();

                var processingResult = await processingService.ProcessAsync(message, cancellationToken);

                switch (processingResult.Outcome)
                {
                    case NotificationProcessingOutcome.Succeeded:
                    case NotificationProcessingOutcome.AlreadyProcessed:
                        break;

                    case NotificationProcessingOutcome.RetryRequired:
                        var retryMessage = new NotificationMessage
                        {
                            NotificationId = message.NotificationId,
                            Type = message.Type,
                            Recipient = message.Recipient,
                            Subject = message.Subject,
                            Content = message.Content,
                            RetryCycle = message.RetryCycle,
                            RetryCount = message.RetryCount + 1
                        };

                        await notificationRetryPublisher.PublishAsync(retryMessage, cancellationToken);

                        break;

                    case NotificationProcessingOutcome.Failed:
                        shouldDeadLetter = true;

                        break;

                    default:
                        throw new InvalidOperationException(
                            $"Unsupported processing outcome: {processingResult.Outcome}.");
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    "Message processing cancelled. DeliveryTag: {DeliveryTag}.",
                    eventArgs.DeliveryTag);

                return;
            }
            catch (Exception ex)
                when (ex is JsonException or InvalidNotificationMessageException)
            {
                logger.LogError(
                    ex,
                    "Invalid notification message. DeliveryTag: {DeliveryTag}.",
                    eventArgs.DeliveryTag);

                await RejectMessageAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    false,
                    cancellationToken);

                return;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Message processing failed. DeliveryTag: {DeliveryTag}.",
                    eventArgs.DeliveryTag);

                await RejectMessageAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    true,
                    cancellationToken);

                return;
            }

            if (shouldDeadLetter)
            {
                await RejectMessageAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    false,
                    cancellationToken);

                return;
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: cancellationToken);

                logger.LogInformation(
                    "Message acknowledged. DeliveryTag: {DeliveryTag}.",
                    eventArgs.DeliveryTag);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    "Message acknowledgement cancelled. DeliveryTag: {DeliveryTag}.",
                    eventArgs.DeliveryTag);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Message acknowledgement failed. DeliveryTag: {DeliveryTag}.",
                    eventArgs.DeliveryTag);

                throw;
            }
        }
        finally
        {
            _processingLock.Release();
        }
    }

    private async Task RejectMessageAsync(IChannel channel, ulong deliveryTag, bool requeue, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            await channel.BasicNackAsync(
                deliveryTag: deliveryTag,
                multiple: false,
                requeue: requeue,
                cancellationToken: cancellationToken);

            logger.LogWarning(
                "Message rejected. DeliveryTag: {DeliveryTag}, Requeue: {Requeue}.",
                deliveryTag,
                requeue);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Message rejection cancelled. DeliveryTag: {DeliveryTag}.",
                deliveryTag);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Message rejection failed. DeliveryTag: {DeliveryTag}.",
                deliveryTag);

            throw;
        }
    }

    private async Task CleanupAsync()
    {
        _isStopping = true;

        var channel = _channel;
        var processingTokenSource = _processingCancellationTokenSource;

        try
        {
            if (processingTokenSource is not null)
                await processingTokenSource.CancelAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Error occurred while cancelling active message processing.");
        }

        try
        {
            if (channel is not null)
                await channel.DisposeAsync();
        }
        finally
        {
            // Do not dispose the token source while an active
            // message handler may still be using it.
            await _processingLock.WaitAsync();

            try
            {
                processingTokenSource?.Dispose();

                _channel = null;
                _consumerTag = null;
                _processingCancellationTokenSource = null;

                logger.LogInformation(
                    "RabbitMQ consumer stopped for queue {QueueName}.",
                    _queueName);

                _queueName = null;
            }
            finally
            {
                _processingLock.Release();
            }
        }
    }

    private static void ValidateMessage([NotNull] NotificationMessage? message)
    {
        if (message is null)
            throw new InvalidNotificationMessageException("Deserialized message is null.");

        if (message.NotificationId == Guid.Empty)
            throw new InvalidNotificationMessageException("NotificationId is empty.");

        if (!Enum.IsDefined(typeof(NotificationType), message.Type))
            throw new InvalidNotificationMessageException(
                $"NotificationType {message.Type} is not defined.");

        if (message.RetryCycle < 0)
            throw new InvalidNotificationMessageException(
                "RetryCycle cannot be negative.");

        if (message.RetryCount < 0 || message.RetryCount > NotificationRetryPolicy.MaximumRetryCount)
            throw new InvalidNotificationMessageException(
                $"RetryCount {message.RetryCount} must be between 0 and {NotificationRetryPolicy.MaximumRetryCount}.");

        if (string.IsNullOrWhiteSpace(message.Recipient))
            throw new InvalidNotificationMessageException("Recipient is null or whitespace.");

        if (string.IsNullOrWhiteSpace(message.Content))
            throw new InvalidNotificationMessageException("Content is null or whitespace.");
    }
}