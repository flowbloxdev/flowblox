using System.Reflection;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.WebBrowser;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Test.Runtime;
using NSubstitute;
using OpenQA.Selenium;

namespace FlowBloxTest.FlowBlocks.Web;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class RetrieveDOMFlowBlockTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Execute_ReadsFreshSnapshotFromExistingSession(bool explicitAssociation)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        CreateFlowBlock<StartFlowBlock>();
        var browserBlock = CreateFlowBlock<WebBrowserFlowBlock>();
        var browser = Substitute.For<WebBrowserBase>();
        browser.DOMContent.Returns("<html>before</html>", "<html>after</html>");
        SetActiveBrowser(browserBlock, browser);
        var retrieve = CreateFlowBlock<RetrieveDOMFlowBlock>(explicitAssociation ? null : browserBlock);
        retrieve.WaitingTimeMilliseconds = 0;
        if (explicitAssociation)
            retrieve.AssociatedWebBrowser = browserBlock;

        var runtime = new FlowBloxUnitTestRuntime(project);
        retrieve.Execute(runtime, null);
        Assert.AreEqual("<html>before</html>", GetResult(retrieve));

        retrieve.Execute(runtime, null);

        Assert.AreEqual("<html>after</html>", GetResult(retrieve));
        Assert.HasCount(2, browser.ReceivedCalls());
    }

    [TestMethod]
    public void Execute_ExplicitAssociationTakesPrecedenceOverPrecedingBrowser()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        CreateFlowBlock<StartFlowBlock>();
        var preceding = CreateFlowBlock<WebBrowserFlowBlock>();
        var associated = CreateFlowBlock<WebBrowserFlowBlock>();
        var browser = Substitute.For<WebBrowserBase>();
        browser.DOMContent.Returns("<html>associated session</html>");
        SetActiveBrowser(associated, browser);
        var retrieve = CreateFlowBlock<RetrieveDOMFlowBlock>(preceding);
        retrieve.WaitingTimeMilliseconds = 0;
        retrieve.AssociatedWebBrowser = associated;

        retrieve.Execute(new FlowBloxUnitTestRuntime(project), null);

        Assert.AreEqual("<html>associated session</html>", GetResult(retrieve));
    }

    [TestMethod]
    public void Execute_ClosedSessionEmitsEmptyDatasetAndScopedFailure()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        CreateFlowBlock<StartFlowBlock>();
        var browserBlock = CreateFlowBlock<WebBrowserFlowBlock>();
        var browser = Substitute.For<WebBrowserBase>();
        browser.DOMContent.Returns(_ => throw new NoSuchWindowException("Session closed."));
        SetActiveBrowser(browserBlock, browser);
        var retrieve = CreateFlowBlock<RetrieveDOMFlowBlock>(browserBlock);
        retrieve.WaitingTimeMilliseconds = 0;

        string? notification = null;
        retrieve.OnWarn += (_, message) => notification = message;
        retrieve.OnError += (_, message) => notification = message;
        retrieve.Execute(new FlowBloxUnitTestRuntime(project), null);

        Assert.HasCount(1, retrieve.GridElementResult.Results);
        Assert.IsNull(GetResult(retrieve));
        Assert.AreEqual(RetrieveDOMFlowBlock.RetrieveDOMNotifications.RetrievalFailed.GetDisplayName(), notification);
    }

    private static string? GetResult(RetrieveDOMFlowBlock retrieve)
    {
        return retrieve.GridElementResult.Results.Single().FieldValueMappings
            .Single(mapping => mapping.Field == retrieve.ResultField).Value;
    }

    private static void SetActiveBrowser(WebBrowserFlowBlock block, WebBrowserBase browser)
    {
        typeof(WebBrowserFlowBlock)
            .GetField("_internalWebBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(block, browser);
    }
}
