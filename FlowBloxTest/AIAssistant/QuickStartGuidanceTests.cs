using FlowBlox.AIAssistant.Tools.Handler;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.PopUp.Provider;
using NSubstitute;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class QuickStartGuidanceTests
{
    [TestMethod]
    public void Service_UsesOnlyRegisteredQuickStartWithMatchingTypeAndAssembly()
    {
        var provider = Substitute.For<IComponentPopupProvider>();
        provider.TargetType.Returns(typeof(QuickStartGuidanceTests));
        provider.IsQuickStart.Returns(true);
        var definition = new QuickStartDefinition(typeof(QuickStartGuidanceTests), "Extension setup", []);
        provider.CreateQuickStart().Returns(definition);
        IQuickStartService quickStartService = new QuickStartService([provider]);

        Assert.IsNull(quickStartService.Get(typeof(QuickStartGuidanceTests).FullName!, "UnregisteredAssembly"));
        Assert.IsNull(quickStartService.Get("Unregistered.Type", typeof(QuickStartGuidanceTests).Assembly.GetName().Name!));
        provider.DidNotReceive().CreateQuickStart();
        Assert.AreSame(definition.Steps, quickStartService.Get(typeof(QuickStartGuidanceTests))!.Steps);

        provider.IsQuickStart.Returns(false);
        Assert.IsNull(quickStartService.Get(typeof(QuickStartGuidanceTests)));
    }

    [TestMethod]
    public void DebugGuidance_ReturnsStepsAndLinksOnceWithoutSendingImages()
    {
        var quickStartService = Substitute.For<IQuickStartService>();
        quickStartService.Get("Extension.Tool", "Extension").Returns(new QuickStartDefinition(
            typeof(QuickStartGuidanceTests),
            "Tool setup",
            [new QuickStartStep("Install", "Download [tool](https://example.com/tool).", [1, 2, 3])]));
        var handler = new RunProjectDebugTestHandler(quickStartService);
        var failure = new ExecutionEnvironmentPrerequisiteFailure
        {
            ComponentName = "Tool",
            QuickStartTargetTypeName = "Extension.Tool",
            QuickStartTargetAssemblyName = "Extension",
            Location = "missing.exe",
            Message = "Executable missing"
        };

        var guidance = handler.BuildSetupGuidance([failure, failure]);

        Assert.HasCount(1, guidance);
        Assert.AreEqual("Executable missing", guidance[0]["message"]?.Value<string>());
        Assert.AreEqual("Download [tool](https://example.com/tool).",
            guidance[0]["quickStart"]?["steps"]?[0]?["description"]?.Value<string>());
        Assert.IsNull(guidance[0]["quickStart"]?["steps"]?[0]?["image"]);
        quickStartService.Received(1).Get("Extension.Tool", "Extension");
    }

    [TestMethod]
    public void DebugGuidance_UnavailableOrBrokenGuidePreservesFailureDiagnostics()
    {
        var quickStartService = Substitute.For<IQuickStartService>();
        quickStartService.Get("Broken.Tool", "Extension").Returns(_ => throw new InvalidOperationException("Broken extension resource"));
        var handler = new RunProjectDebugTestHandler(quickStartService);

        var guidance = handler.BuildSetupGuidance([
            new ExecutionEnvironmentPrerequisiteFailure
            {
                QuickStartTargetTypeName = "Unknown.Tool",
                QuickStartTargetAssemblyName = "Unknown",
                Message = "Unknown tool missing"
            },
            new ExecutionEnvironmentPrerequisiteFailure
            {
                QuickStartTargetTypeName = "Broken.Tool",
                QuickStartTargetAssemblyName = "Extension",
                Message = "Known tool missing"
            }
        ]);

        Assert.HasCount(2, guidance);
        Assert.AreEqual("Unknown tool missing", guidance[0]["message"]?.Value<string>());
        Assert.IsNull(guidance[0]["quickStart"]);
        Assert.AreEqual("Known tool missing", guidance[1]["message"]?.Value<string>());
        Assert.AreEqual("Broken extension resource", guidance[1]["quickStartResolutionError"]?.Value<string>());
    }
}
