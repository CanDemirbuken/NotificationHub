using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace NotificationHub.Infrastructure.Persistence.Converters;

public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
{
}