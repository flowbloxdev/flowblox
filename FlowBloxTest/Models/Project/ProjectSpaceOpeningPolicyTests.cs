using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.SubFlows;
using FlowBlox.UICore.ViewModels;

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
        Assert.IsTrue(model.CanDownloadSelectedVersion);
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
