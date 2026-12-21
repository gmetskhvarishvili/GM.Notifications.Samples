using System.Globalization;
using System.Resources;
using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;
using GM.Notifications.Sample.Common.Resources;
using Microsoft.Extensions.Options;

namespace GM.Notifications.Sample.Application.Notifications.Dispatch;

/// <summary>
/// Which pre-approved WhatsApp template a template key maps to, and which data values fill its body parameters, in
/// order. Bound from the <c>WhatsAppTemplates</c> configuration section, keyed by template key.
/// </summary>
public sealed class WhatsAppTemplateOptions
{
    public Dictionary<string, WhatsAppTemplate> Templates { get; } = new(StringComparer.Ordinal);
}

public sealed class WhatsAppTemplate
{
    public string Name { get; set; } = string.Empty;
    public List<string> Parameters { get; } = [];
}

/// <summary>
/// Renders templates from <c>Common/Resources/NotificationTemplates{Ka,Ru,En}.resx</c>, one neutral resource file per
/// language, so a missing translation is reported (null) and the dispatcher falls back to Georgian, instead of the
/// resource manager falling back silently. Keys are <c>{templateKey}.{Channel}.{Part}</c>: Push.Title, Push.Body,
/// Push.Url, Email.Subject, Email.Body, Sms.Body. Values hold <c>{name}</c> placeholders filled from the data.
/// WhatsApp content is the template name and parameters from <see cref="WhatsAppTemplateOptions"/>.
/// </summary>
public sealed class ResxNotificationTemplateRenderer(IOptions<WhatsAppTemplateOptions> whatsAppTemplates) : INotificationTemplateRenderer
{
    private static readonly Dictionary<string, ResourceManager> ByLanguage = new(StringComparer.Ordinal)
    {
        [NotificationLanguages.Georgian] = Manager("NotificationTemplatesKa"),
        [NotificationLanguages.Russian] = Manager("NotificationTemplatesRu"),
        [NotificationLanguages.English] = Manager("NotificationTemplatesEn"),
    };

    public RenderedContent? Render(
        string templateKey,
        NotificationChannel channel,
        string language,
        IReadOnlyDictionary<string, string> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (channel == NotificationChannel.WhatsApp) return RenderWhatsApp(templateKey, data);
        if (!ByLanguage.TryGetValue(language, out var resources)) return null;

        string? Part(string part) => Fill(resources.GetString($"{templateKey}.{channel}.{part}", CultureInfo.InvariantCulture), data);

        return channel switch
        {
            NotificationChannel.Push when Part("Body") is { } body =>
                new RenderedContent { Title = Part("Title"), Body = body, Url = Part("Url") },
            NotificationChannel.Email when Part("Body") is { } body =>
                new RenderedContent { Subject = Part("Subject"), Body = body },
            NotificationChannel.Sms when Part("Body") is { } body =>
                new RenderedContent { Body = body },
            _ => null,
        };
    }

    private RenderedContent? RenderWhatsApp(string templateKey, IReadOnlyDictionary<string, string> data)
    {
        if (!whatsAppTemplates.Value.Templates.TryGetValue(templateKey, out var template) || string.IsNullOrWhiteSpace(template.Name))
            return null;

        return new RenderedContent
        {
            WhatsAppTemplateName = template.Name,
            WhatsAppParameters = template.Parameters.Select(p => data.GetValueOrDefault(p, string.Empty)).ToList(),
        };
    }

    internal static string? Fill(string? text, IReadOnlyDictionary<string, string> data)
    {
        if (text is null) return null;
        foreach (var (key, value) in data)
        {
            text = text.Replace("{" + key + "}", value, StringComparison.Ordinal);
        }

        return text;
    }

    private static ResourceManager Manager(string name) =>
        new($"GM.Notifications.Sample.Common.Resources.{name}", typeof(StringResource).Assembly);
}
