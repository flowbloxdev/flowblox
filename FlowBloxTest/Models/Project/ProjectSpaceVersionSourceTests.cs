using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Json;
using FlowBlox.Core.Util.Projects;
using Newtonsoft.Json;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProjectSpaceVersionSourceTests
{
    [TestMethod]
    [DataRow("""{"ProjectSpaceVersion":7}""", ProjectSpaceVersionSource.Manual)]
    [DataRow("""{"PropertySelectedFieldMap":{"ProjectSpaceVersion":"$User::Version"}}""", ProjectSpaceVersionSource.Manual)]
    [DataRow("""{"ProjectSpaceVersion":7,"VersionSource":"Working"}""", ProjectSpaceVersionSource.Working)]
    [DataRow("{}", ProjectSpaceVersionSource.LatestStableOrWorking)]
    public void ExecuteProject_PreservesVersionIntentWhenRoundTripping(string json, ProjectSpaceVersionSource expected)
    {
        var block = JsonConvert.DeserializeObject<ExecuteProjectFlowBlock>(json)!;
        var serialized = JsonConvert.SerializeObject(block, JsonSettings.ProjectExport());
        var reloaded = JsonConvert.DeserializeObject<ExecuteProjectFlowBlock>(serialized)!;

        Assert.AreEqual(expected, reloaded.VersionSource);
    }

    [TestMethod]
    public void SessionOverride_AffectsOnlyItsCallAndIsExcludedFromProjectExport()
    {
        const string endpoint = "https://project-space.example.test";
        var owner = new FlowBloxProject { ProjectGuid = Guid.NewGuid(), ProjectSpaceEndpointUri = endpoint };
        var guid = Guid.NewGuid().ToString("N");
        var originalCall = new ExecuteProjectFlowBlock { Name = "FirstCall", ProjectSpaceGuid = guid, ProjectSpaceVersion = 2 };
        var otherCall = new ExecuteProjectFlowBlock { Name = "OtherCall", ProjectSpaceGuid = guid, ProjectSpaceVersion = 2 };
        owner.ProjectSpaceDependencyOverrides[ProjectSpaceDependencyOverride.Key(endpoint, guid, owner.ProjectGuid, null, originalCall.Name)] =
            new ProjectSpaceDependencyOverride { Source = ProjectSpaceVersionSource.Working };

        var temporaryTarget = originalCall.ResolveTarget(owner);
        Assert.AreEqual(ProjectSpaceVersionSource.Working, temporaryTarget.VersionSource);
        Assert.IsNull(temporaryTarget.Version);
        Assert.IsNull(temporaryTarget.LocalWorkingFile);
        Assert.AreEqual(2, otherCall.ResolveTarget(owner).Version);
        owner.ProjectSpaceVersion = 4;
        Assert.AreEqual(2, originalCall.ResolveTarget(owner).Version);
        Assert.AreEqual(ProjectSpaceVersionSource.Manual, originalCall.VersionSource);
        var definition = JsonConvert.SerializeObject(owner, JsonSettings.ProjectExport());
        Assert.IsFalse(definition.Contains(nameof(FlowBloxProject.ProjectSpaceDependencyOverrides), StringComparison.Ordinal));
    }

    [TestMethod]
    public void LatestStable_SelectsNewestDownloadableVersionAndAllowsWorkingFallback()
    {
        var project = new FbProjectResult
        {
            Versions =
            [
                new() { VersionNumber = 2 },
                new() { VersionNumber = 1, HasContent = true },
                new() { VersionNumber = 3, HasContent = false }
            ]
        };

        Assert.AreEqual(2, ProjectSpaceVersionResolver.LatestStable(project).VersionNumber);
        project.Versions.RemoveAll(version => version.HasContent != false);
        Assert.IsNull(ProjectSpaceVersionResolver.LatestStable(project));
    }

    [TestMethod]
    public void WorkingCopyModes_UseOnlyAnExplicitlyPreferredMatchingLocalWorkingCopy()
    {
        const string endpoint = "https://project-space.example.test";
        var directory = Directory.CreateTempSubdirectory("FlowBlox-DependencyVersion-");
        try
        {
            var file = Path.Combine(directory.FullName, "child.fbprj");
            File.WriteAllText(file, """{"ProjectName":"Saved working child","UserFields":[],"ManagedObjects":[],"FlowBlocks":[]}""");
            var localData = new FlowBloxProjectLocalData
            {
                ProjectSpaceGuid = Guid.NewGuid().ToString("N"),
                ProjectSpaceEndpointUri = endpoint
            };
            var sidecar = Path.ChangeExtension(file, ".fblocaldata");
            File.WriteAllText(sidecar, JsonConvert.SerializeObject(localData));

            var owner = new FlowBloxProject { ProjectGuid = Guid.NewGuid(), ProjectSpaceEndpointUri = endpoint };
            var block = new ExecuteProjectFlowBlock { Name = "Child", ProjectSpaceGuid = localData.ProjectSpaceGuid };
            var key = ProjectSpaceDependencyOverride.Key(endpoint, block.ProjectSpaceGuid, owner.ProjectGuid, null, block.Name);
            owner.ProjectSpaceDependencyOverrides[key] = new ProjectSpaceDependencyOverride
            {
                Source = ProjectSpaceVersionSource.Working,
                WorkingCopyMode = ProjectSpaceWorkingCopyMode.Remote,
                LocalWorkingFile = file
            };
            Assert.IsNull(block.ResolveTarget(owner).LocalWorkingFile);

            var preferLocal = new ProjectSpaceDependencyOverride
            {
                Source = ProjectSpaceVersionSource.Working,
                WorkingCopyMode = ProjectSpaceWorkingCopyMode.PreferLocal,
                LocalWorkingFile = file
            };
            owner.ProjectSpaceDependencyOverrides[key] = preferLocal;
            Assert.AreEqual(file, block.ResolveTarget(owner).LocalWorkingFile);
            Assert.AreEqual("Saved working child", block.GetReferencedProject(owner).ProjectName);

            localData.ProjectSpaceVersion = 2;
            File.WriteAllText(sidecar, JsonConvert.SerializeObject(localData));
            Assert.IsNull(block.ResolveTarget(owner).LocalWorkingFile);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void LocalOverrides_RoundTripInSidecarAndFollowRootCallWhenSavedAsNewProject()
    {
        const string endpoint = "https://project-space.example.test";
        const string blockName = "Call";
        var directory = Directory.CreateTempSubdirectory("FlowBlox-DependencyMetadata-");
        try
        {
            var file = Path.Combine(directory.FullName, "parent.fbprj");
            var project = new FlowBloxProject { ProjectGuid = Guid.NewGuid(), ProjectName = "Local parent" };
            project.Save(file);
            var originalPublishable = project.State.CapturePublishedFingerprint();
            var child = Guid.NewGuid().ToString("N");
            var key = ProjectSpaceDependencyOverride.Key(endpoint, child, project.ProjectGuid, null, blockName);
            project.ProjectSpaceDependencyOverrides[key] = new ProjectSpaceDependencyOverride
            {
                Source = ProjectSpaceVersionSource.Manual,
                Version = 3
            };
            project.State.NotifyChange();
            Assert.AreEqual(ProjectSaveState.Unsaved, project.State.LocalSaveState);
            Assert.AreEqual(originalPublishable, project.State.CapturePublishedFingerprint());

            project.Save(file);
            var loaded = FlowBloxProject.FromFile(file);
            Assert.AreEqual(ProjectSaveState.Saved, loaded.State.LocalSaveState);
            Assert.AreEqual(3, loaded.ProjectSpaceDependencyOverrides[key].Version);
            Assert.IsFalse(File.ReadAllText(file).Contains(nameof(FlowBloxProject.ProjectSpaceDependencyOverrides), StringComparison.Ordinal));

            var copy = Path.Combine(directory.FullName, "copy.fbprj");
            loaded.Save(copy, generateNewProjectGuid: true);
            var restoredCopy = FlowBloxProject.FromFile(copy);
            var copiedKey = ProjectSpaceDependencyOverride.Key(endpoint, child, restoredCopy.ProjectGuid, null, blockName);
            Assert.AreEqual(3, restoredCopy.ProjectSpaceDependencyOverrides[copiedKey].Version);
            Assert.IsFalse(restoredCopy.ProjectSpaceDependencyOverrides.ContainsKey(key));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
