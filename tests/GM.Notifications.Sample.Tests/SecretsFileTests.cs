using GM.Notifications.Sample.Infrastructure;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GM.Notifications.Sample.Tests;

public sealed class SecretsFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    [Fact]
    public void TheSecretsFile_FillsWhatAppsettingsLeavesEmpty()
    {
        File.WriteAllText(Path.Combine(_folder, "appsettings.json"), """{ "Email": { "SmtpPort": 587, "Password": "" } }""");
        Assert.Equal("", Load()["Email:Password"]);

        File.WriteAllText(Path.Combine(_folder, SecretsFile.Name), """{ "Email": { "Password": "from-the-file" } }""");
        Assert.Equal(("from-the-file", "587"), (Load()["Email:Password"], Load()["Email:SmtpPort"]));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private IConfigurationRoot Load() =>
        new ConfigurationBuilder().SetBasePath(_folder).AddJsonFile("appsettings.json").AddSecretsFile().Build();
}
