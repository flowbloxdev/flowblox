using FlowBlox.Core.Models.Components.Knowledge.PassageReduction;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.Json;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProjectImportMigrationTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Import_LegacyPath_AppliesMigrationWithAndWithoutLocalFile(bool hasLocalFile)
    {
        const string json = """
            {
              "ProjectName": "Legacy import fixture",
              "FlowBlocks": [{
                "$type": "FlowBlox.Core.Models.FlowBlocks.Json.JPathSelectorFlowBlock, FlowBlox.Core",
                "Version": "1.0.0.0",
                "Name": "ReadValue",
                "Path": "/answer",
                "JsonContent": "{\"answer\":42}"
              }]
            }
            """;
        var projectSpaceGuid = hasLocalFile ? null : "56c79b9db7ee4a0097f74eb61f77fdb9";
        var project = FlowBloxProject.FromJsonContents(
            json,
            null,
            projectSpaceGuid: projectSpaceGuid,
            fileNameForAdjustments: hasLocalFile ? Path.Combine(Path.GetTempPath(), "migration.fbprj") : null);

        var selector = project.FlowBlocks.OfType<JPathSelectorFlowBlock>().Single();
        Assert.AreEqual(42, JObject.Parse(selector.JsonContent).SelectToken(selector.Path)?.Value<int>());
        Assert.AreEqual(projectSpaceGuid, project.ProjectSpaceGuid);
    }

    [TestMethod]
    public void Import_PreservesTheRepeatedPassageReducerLinkAfterItsNamespaceChanges()
    {
        const string json = """
            {
              "ProjectName": "Saved context selection",
              "ManagedObjects": [{
                "$id": "1",
                "$type": "FlowBlox.Core.Models.Components.Knowledge.RepeatedPassageReducer, FlowBlox.Core",
                "Name": "EvidenceReducer",
                "MinimumRepeatedSourceCount": 7
              }],
              "FlowBlocks": [{
                "$type": "FlowBlox.Core.Models.FlowBlocks.AI.OnnxContextSelectionFlowBlock, FlowBlox.Core",
                "Name": "SelectEvidence",
                "PassageReducer": { "$ref": "1" }
              }]
            }
            """;

        var project = FlowBloxProject.FromJsonContents(json, null);
        var saved = JsonConvert.SerializeObject(project, JsonSettings.ProjectExport());
        var reloaded = FlowBloxProject.FromJsonContents(saved, null);

        var reducer = reloaded.ManagedObjects.OfType<RepeatedPassageReducer>().Single();
        var selector = reloaded.FlowBlocks.OfType<OnnxContextSelectionFlowBlock>().Single();
        Assert.AreEqual(7, reducer.MinimumRepeatedSourceCount);
        Assert.AreSame(reducer, selector.PassageReducer);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Import_UsesTheEffectiveApplicationVersionAndDoesNotRepeatNewMigrations()
    {
        const string definition = """
            {
              "FlowBlocks": [{
                "$type": "FlowBlox.Core.Models.FlowBlocks.Json.JPathSelectorFlowBlock, FlowBlox.Core",
                "Version": "1.2.3",
                "Path": "/answer"
              }]
            }
            """;
        var previousOverride = FlowBloxApplicationVersion.Override;
        var migration = new RecordedComponentMigration(new Version(1, 2, 4, 0));
        var laterMigration = new RecordedComponentMigration(new Version(1, 2, 5, 0));
        try
        {
            FlowBloxApplicationVersion.ConfigureFromArguments(["--app-version", "1.2.3"]);
            var before = FlowBloxProject.MigrateJson(definition, [migration, laterMigration]);
            Assert.AreEqual("/answer", JObject.Parse(before)["FlowBlocks"]![0]!["Path"]!.Value<string>());
            Assert.AreEqual(0, migration.Calls);

            FlowBloxApplicationVersion.ConfigureFromArguments(["--app-version=1.2.4"]);
            var migrated = FlowBloxProject.MigrateJson(before, [migration, laterMigration]);
            var component = JObject.Parse(migrated)["FlowBlocks"]![0]!;
            Assert.AreEqual("$.answer", component["Path"]!.Value<string>());
            Assert.AreEqual("1.2.4.0", component["Version"]!.Value<string>());
            Assert.AreEqual("1.2.4.0", new JPathSelectorFlowBlock().Version);
            Assert.AreEqual(1, migration.Calls);
            Assert.AreEqual(0, laterMigration.Calls);

            FlowBloxProject.MigrateJson(migrated, [migration, laterMigration]);
            Assert.AreEqual(1, migration.Calls);
        }
        finally
        {
            FlowBloxApplicationVersion.ConfigureFromArguments(previousOverride == null
                ? [] : ["--app-version", previousOverride.ToString(3)]);
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void StartupOverride_PreservesProjectArgumentsAndDoesNotEnterScheduledTasks()
    {
        var previousOverride = FlowBloxApplicationVersion.Override;
        try
        {
            var args = FlowBloxApplicationVersion.ConfigureFromArguments(["--project", "example.fbprj", "--app-version", "1.2.4"]);
            CollectionAssert.AreEqual(new[] { "--project", "example.fbprj" }, args);
            Assert.AreEqual(new Version(1, 2, 4, 0), FlowBloxApplicationVersion.GetVersion());
            Assert.ThrowsExactly<ArgumentException>(() => FlowBloxApplicationVersion.ConfigureFromArguments(["--app-version", "invalid"]));

            var runner = new RunnerHostResolver.RunnerHostCommand("runner.exe");
            StringAssert.Contains(runner.BuildArguments("request.json", "response.json"), "--app-version 1.2.4");
            Assert.IsFalse(runner.BuildArguments("request.json", "response.json", includeVersionOverride: false)
                .Contains("--app-version", StringComparison.Ordinal));
        }
        finally
        {
            FlowBloxApplicationVersion.ConfigureFromArguments(previousOverride == null
                ? [] : ["--app-version", previousOverride.ToString(3)]);
        }
    }
}
