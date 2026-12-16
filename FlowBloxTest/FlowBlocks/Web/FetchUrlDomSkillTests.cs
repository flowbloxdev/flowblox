using System.Diagnostics;
using System.Reflection;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Models.FlowBlocks.WebBrowser;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Test.Runtime;
using NSubstitute;

namespace FlowBloxTest.FlowBlocks.Web;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class FetchUrlDomSkillTests
{
    [TestMethod]
    public void Execute_DefaultInputsPreserveDOMOutputWithoutAdditionalWait()
    {
        var project = LoadSkill();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var browser = Substitute.For<WebBrowserBase>();
        browser.DOMContent.Returns("<html>ready</html>");
        SetBrowser(project, browser);

        using var runtime = new FlowBloxUnitTestRuntime(project);
        runtime.Execute();

        Assert.AreEqual("<html>ready</html>", runtime.GetOutputDatasets("ProjectOutput_DOM").Single().Values["DOM"]);
        browser.Received(1).Open("https://example.test/dynamic");
    }

    [TestMethod]
    public void Execute_ReadsDOMAfterConfiguredWaitWithoutReload()
    {
        const int waitingTime = 50;
        var project = LoadSkill();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        project.UserFields.Single(field => field.Name == "Input_DOMRetrievalWaitingTimeMilliseconds").StringValue = waitingTime.ToString();
        var sincePageReady = new Stopwatch();
        var browser = Substitute.For<WebBrowserBase>();
        browser.When(instance => instance.Open(Arg.Any<string>())).Do(_ => sincePageReady.Restart());
        browser.DOMContent.Returns(_ => sincePageReady.ElapsedMilliseconds >= waitingTime
            ? "<html>asynchronously loaded</html>"
            : "<html>initial shell</html>");
        SetBrowser(project, browser);

        using var runtime = new FlowBloxUnitTestRuntime(project);
        runtime.Execute();

        Assert.AreEqual("<html>asynchronously loaded</html>", runtime.GetOutputDatasets("ProjectOutput_DOM").Single().Values["DOM"]);
        browser.Received(1).Open("https://example.test/dynamic");
    }

    private static FlowBloxProject LoadSkill()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "../../../../FlowBlox.Build/data/skill_project/FetchUrlDom.fbprj"));
        var project = FlowBloxProject.FromFile(path);
        FlowBloxProjectManager.Instance.InitializeScopedProject(project);
        project.UserFields.Single(field => field.Name == "Input_Url").StringValue = "https://example.test/dynamic";
        return project;
    }

    private static WebBrowserFlowBlock SetBrowser(FlowBloxProject project, WebBrowserBase browser)
    {
        var block = project.FlowBlocks.OfType<WebBrowserFlowBlock>().Single();
        typeof(WebBrowserFlowBlock)
            .GetField("_internalWebBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(block, browser);
        return block;
    }
}
