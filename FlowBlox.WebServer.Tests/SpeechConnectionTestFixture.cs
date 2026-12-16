using System.Text.Json;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.WebServer;
using FlowBlox.Core.Util;
using FlowBlox.WebServer.Models;
using FlowBlox.WebServer.Services;
using Microsoft.AspNetCore.DataProtection;

namespace FlowBlox.WebServer.Tests;

internal sealed class SpeechConnectionTestFixture : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "flowblox-speech-availability-" + Guid.NewGuid().ToString("N"));
    private readonly OptionElement _originalEndpointOption;
    public SpeechApiTestHandler Handler { get; } = new();
    public SpeechConnectionService Connection { get; }

    public SpeechConnectionTestFixture(bool configured = false, string endpoint = "https://example.test/skill-api/")
    {
        var options = FlowBloxOptions.GetOptionInstance();
        _originalEndpointOption = options.GetOption(OptionsConstants.ApiSkillServiceBaseUrl);
        options.OptionCollection[OptionsConstants.ApiSkillServiceBaseUrl] = new OptionElement(
            OptionsConstants.ApiSkillServiceBaseUrl,
            endpoint,
            "Synthetic Skill API endpoint.",
            OptionElement.OptionType.Text);
        Directory.CreateDirectory(_directory);
        var provider = new EphemeralDataProtectionProvider();
        var path = Path.Combine(_directory, "connection.protected");
        if (configured)
        {
            var settings = new SpeechConnectionSettings
            {
                Endpoint = "https://example.test/skill-api/",
                InstallationToken = "demo-token",
                InstallationId = "demo-installation"
            };
            File.WriteAllText(path, provider.CreateProtector("FlowBlox.Speech.Connection.v1").Protect(JsonSerializer.Serialize(settings)));
        }
        Connection = new SpeechConnectionService(provider, new WebServerConfiguration(), new HttpClient(Handler), path);
    }

    public void Dispose()
    {
        Connection.Dispose();
        var options = FlowBloxOptions.GetOptionInstance();
        if (_originalEndpointOption == null)
            options.OptionCollection.Remove(OptionsConstants.ApiSkillServiceBaseUrl);
        else
            options.OptionCollection[OptionsConstants.ApiSkillServiceBaseUrl] = _originalEndpointOption;
        Directory.Delete(_directory, recursive: true);
    }
}
