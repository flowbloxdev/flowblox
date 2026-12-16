using System.Reflection;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Models.FlowBlocks.WebBrowser;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Test.Runtime;
using NSubstitute;
using OpenQA.Selenium;

namespace FlowBloxTest.FlowBlocks.Web;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class WebEventClearTests : FlowBloxTestsBase
{
    [TestMethod]
    public void ClearElement_ClearsSelectedElementWithoutTyping()
    {
        var driver = Substitute.For<IWebDriver>();
        var element = Substitute.For<IWebElement>();
        driver.FindElement(Arg.Any<By>()).Returns(element);
        var browser = new EnterTextTestBrowser(driver);

        var result = browser.ClearElement("#demo", WebEventSelectionMode.CssSelector);

        Assert.IsTrue(result.Success);
        element.Received(1).Clear();
        element.DidNotReceive().SendKeys(Arg.Any<string>());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Execute_ClearEmitsCurrentDomOrEmptyResultOnFailure(bool success)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        CreateFlowBlock<StartFlowBlock>();
        var browserBlock = CreateFlowBlock<WebBrowserFlowBlock>();
        var browser = Substitute.For<WebBrowserBase>();
        browser.ClearElement("#demo", WebEventSelectionMode.CssSelector)
            .Returns(new WebBrowserActionResult
            {
                Success = success,
                Status = WebBrowserActionStatus.ElementNotApplicable
            });
        browser.DOMContent.Returns("<input id='demo' value=''>");
        typeof(WebBrowserFlowBlock)
            .GetField("_internalWebBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(browserBlock, browser);
        var block = CreateFlowBlock<WebEventFlowBlock>(browserBlock);
        block.WebBrowserEventType = WebEventFlowBlock.WebBrowserEventTypes.Clear;
        block.CSSSelector = "#demo";
        block.WaitingTimeAfterExecution = 0;
        var runtime = new FlowBloxUnitTestRuntime(project);

        Assert.IsTrue(block.Execute(runtime, null!));

        browser.Received(1).ClearElement("#demo", WebEventSelectionMode.CssSelector);
        var result = block.GridElementResult.Results.Single().FieldValueMappings
            .Single(mapping => mapping.Field == block.ResultField).Value;
        Assert.AreEqual(success ? "<input id='demo' value=''>" : null, result);
    }
}
