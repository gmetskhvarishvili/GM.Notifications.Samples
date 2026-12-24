using System.Reflection;
using GM.API.Application.Behaviours;
using GM.Mediator;
using GM.Mediator.Contracts;
using GM.Notifications.Dispatching;
using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Sample.Application.Notifications;
using GM.Notifications.Sample.Application.Notifications.Dispatch;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GM.Notifications.Sample.Application;

public static class DependencyInjection
{
    public static void AddApplication(this IServiceCollection services)
    {
        services.AddGMMediator(Assembly.GetExecutingAssembly());
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(RequestPerformanceBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(RequestValidationBehavior<,>));
    }

    /// <summary>
    /// The preference-aware dispatcher (GM.Notifications.Dispatching) with the sample's categories, its recipient
    /// store and writer over this service's tables, and the resx template renderer. Settings:
    /// <c>Notifications:DeepLinkBaseUrl</c> and <c>WhatsAppTemplates</c>.
    /// </summary>
    public static IServiceCollection AddNotificationDispatch(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddGMNotificationDispatching(options =>
        {
            NotificationCategories.Register(options);
            options.DeepLinkBaseUrl = configuration["Notifications:DeepLinkBaseUrl"];
        });

        services.AddOptions<WhatsAppTemplateOptions>().Configure(options =>
        {
            foreach (var section in configuration.GetSection("WhatsAppTemplates").GetChildren())
            {
                var template = new WhatsAppTemplate { Name = section["Name"] ?? string.Empty };
                template.Parameters.AddRange(section.GetSection("Parameters").GetChildren()
                    .Select(p => p.Value).OfType<string>());
                options.Templates[section.Key] = template;
            }
        });

        services.AddScoped<INotificationRecipientStore, RecipientStore>();
        services.AddScoped<INotificationWriter, NotificationWriter>();
        services.AddScoped<InboxOnlyNotifications>();
        services.AddSingleton<INotificationTemplateRenderer, ResxNotificationTemplateRenderer>();
        return services;
    }
}
