using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Integrations.Models;
using FlowBlox.WebServer.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;

namespace FlowBlox.WebServer.Tests;

[TestClass]
public sealed class SpeechServiceTests
{
    [TestMethod]
    public void ConflictingPortsAreRejectedBeforeConfigurationIsSaved()
    {
        var errors = FlowBlox.Core.Validations.FlowBloxComponentValidator.Validate(
            new FlowBlox.Core.Models.WebServer.WebServerConfiguration { Port = 9001, IntegrationPort = 9001 });
        Assert.IsTrue(errors.Count > 0);
    }

    [TestMethod]
    public async Task ExpiredJobCannotReachCatalogOrRunner()
    {
        var dashboard = new DashboardService(NullLogger<DashboardService>.Instance);
        var commands = new SpeechCommandService(dashboard);
        var result = await commands.ProcessAsync(new SkillJob
        {
            Owner = "synthetic",
            ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(-1),
            Payload = new CommandInvocation { CommandName = "synthetic" }
        }, CancellationToken.None);
        Assert.AreEqual("error", result.Kind);
        Assert.AreEqual(0, dashboard.Projects.Count);
    }

    [TestMethod]
    public void ConcurrentConfigurationSavePreservesNewerMetadata()
    {
        var directory = Path.Combine(Path.GetTempPath(), "flowblox-speech-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new ProjectSpeechConfigurations(Path.Combine(directory, "speech.json"));
            var project = Guid.NewGuid();
            var first = store.Get(project);
            var expected = JsonConvert.SerializeObject(first);
            var second = store.Get(project);
            second.Parameters.Add(new SpeechParameter { FieldName = "year", Question = "Existing question" });
            store.Save(second);
            first.Parameters.Add(new SpeechParameter { FieldName = "other", Question = "Stale edit" });
            Assert.ThrowsExactly<InvalidOperationException>(() => store.Save(first, expected));
            Assert.AreEqual("Existing question", store.Get(project).Parameters.Single().Question);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [TestMethod]
    public void ReadOnlyDeveloperProfileCannotBecomeACommand()
    {
        var directory = Path.Combine(Path.GetTempPath(), "flowblox-speech-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new ProjectSpeechConfigurations(Path.Combine(directory, "speech.json"));
            Assert.ThrowsExactly<ArgumentException>(() => store.Save(new SpeechProjectConfiguration
            {
                ProjectGuid = Guid.NewGuid(),
                Commands = [new SpeechCommand { Name = "synthetic", Enabled = true, ProfileId = Guid.Empty }]
            }));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

}
