namespace NotificationHub.Core.Exceptions;

public sealed class PermanentNotificationException(string message, Exception? innerException = null) : Exception(message, innerException) { }