using Microsoft.Extensions.Configuration;

namespace GM.Notifications.Sample.Infrastructure;

/// <summary>Passwords and tokens of this computer, kept out of <c>appsettings.json</c> and out of git.</summary>
public static class SecretsFile
{
    public const string Name = "appsecrets.json";

    /// <summary>
    /// Reads <see cref="Name"/> next to the app, when there is one, over what is in <c>appsettings.json</c>. Environment variables
    /// still come last.
    /// </summary>
    public static IConfigurationBuilder AddSecretsFile(this IConfigurationBuilder configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.AddJsonFile(Name, optional: true).AddEnvironmentVariables();
    }
}
