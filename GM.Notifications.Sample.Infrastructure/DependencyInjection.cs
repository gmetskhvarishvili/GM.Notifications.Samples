using GM.HealthChecks.EntityFramework;
using GM.Messaging;
using GM.Notifications;
using GM.Notifications.Options;
using GM.Notifications.Push.Abstractions;
using GM.Notifications.Sample.Persistence.Context;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GM.Notifications.Sample.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var notificationOptions = new NotificationOptions();
        configuration.GetSection("NotificationOptions").Bind(notificationOptions);
        services.AddSingleton(notificationOptions);

        // Add all GM Notifications services
        services.AddGMNotifications(configuration);
        // Firebase instead of the library's Expo sender.
        services.AddSingleton<IPushSenderService, FirebasePushSender>();

        // Readiness (/health/ready) checks that ApplicationDbContext can reach its database.
        services.AddHealthChecks()
            .AddGMDatabaseCheck<ApplicationDbContext>();

        return services;
    }

    /// <summary>GM.Messaging (Wolverine + RabbitMQ from configuration).</summary>
    public static IServiceCollection AddConsumerWorkerInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddGMMessaging(configuration);
        return services;
    }
}