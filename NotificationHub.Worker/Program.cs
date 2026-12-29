using NotificationHub.Infrastructure;

namespace NotificationHub.Worker
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = Host.CreateApplicationBuilder(args);

            builder.Services.AddInfrastructure(builder.Configuration);

            builder.Services.AddHostedService<NotificationWorker>();

            builder.Services.Configure<HostOptions>(options =>
            {
                options.ShutdownTimeout = TimeSpan.FromSeconds(45);
            });

            var host = builder.Build();

            await host.Services.InitializeRabbitMqAsync();

            await host.RunAsync();
        }
    }
}
