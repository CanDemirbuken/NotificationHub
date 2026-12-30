namespace NotificationHub.Core.Exceptions;

public sealed class TransientNotificationException(string message, Exception? innerException = null) : Exception(message, innerException) { }