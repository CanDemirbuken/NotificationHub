using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NotificationHub.Core.Interfaces;
using NotificationHub.Infrastructure.Configurations;
using NotificationHub.Infrastructure.Messaging;
using NotificationHub.Infrastructure.Persistence;
using NotificationHub.Infrastructure.Senders;
using NotificationHub.Infrastructure.Services;
using RabbitMQ.Client;

namespace NotificationHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<NotificationDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("DefaultConnection")));

        services.Configure<RabbitMqSettings>(configuration.GetSection(RabbitMqSettings.SectionName));
        services.AddSingleton<RabbitMqTopologyInitializer>();
        services.AddSingleton<IRabbitMqConnectionManager, RabbitMqConnectionManager>();
        services.AddSingleton<INotificationPublisher, RabbitMqNotificationPublisher>();
        services.AddSingleton<INotificationRetryPublisher, RabbitMqNotificationRetryPublisher>();

        services.AddScoped<INotificationService, NotificationService>();

        services.AddSingleton<INotificationSender, EmailSender>();
        services.AddSingleton<INotificationSender, SmsSender>();
        services.AddSingleton<INotificationSender, PushSender>();

        services.AddScoped<INotificationProcessingService, NotificationProcessingService>();

        return services;
    }

    public static async Task InitializeRabbitMqAsync(this IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        var connectionManager = serviceProvider.GetRequiredService<IRabbitMqConnectionManager>();
        var topologyInitializer = serviceProvider.GetRequiredService<RabbitMqTopologyInitializer>();

        await using var channel = await connectionManager.CreateChannelAsync(cancellationToken);
        await topologyInitializer.InitializeAsync(channel, cancellationToken);
    }
}