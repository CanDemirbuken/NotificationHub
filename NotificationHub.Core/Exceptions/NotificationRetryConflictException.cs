namespace NotificationHub.Core.Exceptions;

public sealed class NotificationRetryConflictException(string message) : Exception(message) { }