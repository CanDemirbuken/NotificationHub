namespace NotificationHub.Core.Exceptions;

public sealed class InvalidNotificationMessageException(string message) : Exception(message) { }