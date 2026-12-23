using FlowBlox.UICore.SubFlows;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.Core.Util;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.ViewModels.PSProjects;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProjectSpaceOpeningPolicyTests
{
    [TestMethod]
    public void BrowseOnlyPolicyBlocksWorkingAndStableOpeningButKeepsDownloadsAvailable()
    {
        var model = new PSProjectsViewModel(null, loadRemoteData: false, allowProjectOpen: false)
        {
            SelectedProject = new FbProjectResult { Guid = Guid.NewGuid().ToString("N"), Name = "Synthetic project" },
            SelectedVersion = new FbProjectVersionResult { VersionNumber = 1 }
        };

        Assert.IsTrue(model.IsProjectSelected);
        Assert.IsFalse(model.OpenProjectCommand.CanExecute(null));
        Assert.IsFalse(model.OpenVersionCommand.CanExecute(null));
        Assert.IsFalse(model.ShowOpenVersionChoices);
        Assert.IsTrue(model.CanDownloadSelectedVersion);
    }

    [TestMethod]
    public void PickerDefaultsToWorkingForMyProjectsAndLatestStableForPublicSearch()
    {
        var stable = new FbProjectVersionResult { VersionNumber = 2, HasContent = true };
        var metadataOnly = new FbProjectVersionResult { VersionNumber = 3, HasContent = false };
        var model = new PSProjectsViewModel(null, loadRemoteData: false)
        {
            SelectedProject = new FbProjectResult
            {
                Guid = Guid.NewGuid().ToString("N"),
                Visibility = FbProjectVisibility.Public,
                Versions = [stable, metadataOnly]
            }
        };

        Assert.AreSame(stable, model.OpeningVersion);
        Assert.HasCount(3, model.OpenVersionChoices);
        model.IsMine = true;
        Assert.IsTrue(model.ShowOpenVersionChoices);
        Assert.AreEqual(ProjectSpaceVersionSource.Working, (ProjectSpaceVersionSource)model.OpenVersionChoice!);
        Assert.IsNull(model.OpeningVersion);
        model.OpenVersionChoice = stable;
        Assert.AreSame(stable, model.OpeningVersion);
        model.IsMine = false;
        Assert.AreEqual(ProjectSpaceVersionSource.LatestStableOrWorking, (ProjectSpaceVersionSource)model.OpenVersionChoice!);
        model.OpenVersionChoice = ProjectSpaceVersionSource.Working;
        Assert.IsNull(model.OpeningVersion);
    }

    [TestMethod]
    [DoNotParallelize]
    public void RememberedStableVersionIsScopedToItsEndpointProjectAndList()
    {
        const string endpoint = "https://project-space.example.test";
        var stable = new FbProjectVersionResult { VersionNumber = 4 };
        var project = new FbProjectResult { Guid = Guid.NewGuid().ToString("N"), Versions = [stable] };
        var otherProject = new FbProjectResult { Guid = Guid.NewGuid().ToString("N"), Versions = [stable] };
        var options = FlowBloxOptions.GetOptionInstance();
        var mine = options.GetOption(OptionsConstants.ProjectSpaceViewOwnOpenVersion);
        var publicProjects = options.GetOption(OptionsConstants.ProjectSpaceViewPublicOpenVersion);
        var previousMine = mine.PersistentValue;
        var previousPublic = publicProjects.PersistentValue;
        var previousDirectory = GlobalPaths.UserDataDirectory;
        var directory = Directory.CreateTempSubdirectory("FlowBlox-OpenVersionPreference-");
        GlobalPaths.UseUserDataDirectory(directory.FullName);
        try
        {
            ProjectSpaceOpenVersionPreference.Save(true, endpoint, project, stable);
            ProjectSpaceOpenVersionPreference.Save(false, endpoint, project, ProjectSpaceVersionSource.Working);

            Assert.IsTrue(File.Exists(GlobalPaths.GlobalConfigurationXml));
            Assert.AreSame(stable, ProjectSpaceOpenVersionPreference.Read(true, endpoint + "/", project));
            Assert.AreEqual(ProjectSpaceVersionSource.Working, (ProjectSpaceVersionSource)ProjectSpaceOpenVersionPreference.Read(false, endpoint, project));
            Assert.AreEqual(ProjectSpaceVersionSource.Working, (ProjectSpaceVersionSource)ProjectSpaceOpenVersionPreference.Read(true, endpoint, otherProject));
            Assert.AreEqual(ProjectSpaceVersionSource.Working,
                (ProjectSpaceVersionSource)ProjectSpaceOpenVersionPreference.Read(true, "https://another-space.example.test", project));
            stable.HasContent = false;
            Assert.AreEqual(ProjectSpaceVersionSource.Working, (ProjectSpaceVersionSource)ProjectSpaceOpenVersionPreference.Read(true, endpoint, project));
        }
        finally
        {
            mine.PersistentValue = previousMine;
            publicProjects.PersistentValue = previousPublic;
            GlobalPaths.UseUserDataDirectory(previousDirectory);
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void BrowseOnlyDependencyGraphKeepsDescriptionsReadableWithoutAnOpeningBypass()
    {
        var node = new SubFlowGraphNode
        {
            Project = new SubFlowProject
            {
                Name = "Synthetic dependency",
                Reference = new SubFlowReference { FilePath = "synthetic.fbprj" }
            }
        };

        var restricted = new SubFlowNodeViewModel(node, allowProjectOpen: false);

        Assert.IsTrue(restricted.CanRead);
        Assert.IsFalse(restricted.CanOpen);
        Assert.IsTrue(new SubFlowNodeViewModel(node).CanOpen);
    }
}
