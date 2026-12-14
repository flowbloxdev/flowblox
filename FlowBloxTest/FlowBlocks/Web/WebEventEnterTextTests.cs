using System.Reflection;
using FlowBlox.Core.Enums;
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
public sealed class WebEventEnterTextTests : FlowBloxTestsBase
{
    [TestMethod]
    public void EnterText_WithoutClearingPreservesOverridesOfTheExistingOverload()
    {
        var browser = Substitute.For<WebBrowserBase>();
        var expected = new WebBrowserActionResult { Success = true };
        browser.EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector).Returns(expected);
        browser.When(instance => instance.EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector, false))
            .CallBase();

        var result = browser.EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector, false);

        Assert.AreSame(expected, result);
        browser.Received(1).EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector);
    }

    [TestMethod]
    [DataRow(false, "ExistingNew")]
    [DataRow(true, "New")]
    public void EnterText_ClearsBeforeTypingOnlyWhenRequested(bool clearExistingContent, string expectedContent)
    {
        var driver = Substitute.For<IWebDriver>();
        var element = Substitute.For<IWebElement>();
        driver.FindElement(Arg.Any<By>()).Returns(element);
        var content = "Existing";
        element.When(input => input.Clear()).Do(_ => content = string.Empty);
        element.When(input => input.SendKeys(Arg.Any<string>())).Do(call => content += call.Arg<string>());
        var browser = new EnterTextTestBrowser(driver);

        var result = browser.EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector, clearExistingContent);

        Assert.IsTrue(result.Success);
        Assert.AreEqual(expectedContent, content);
    }

    [TestMethod]
    public void EnterText_FailedClearDoesNotTypeIntoExistingContent()
    {
        var driver = Substitute.For<IWebDriver>();
        var element = Substitute.For<IWebElement>();
        driver.FindElement(Arg.Any<By>()).Returns(element);
        element.When(input => input.Clear()).Do(_ => throw new InvalidElementStateException("Demo input is read-only."));
        var browser = new EnterTextTestBrowser(driver);

        var result = browser.EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector, true);

        Assert.IsFalse(result.Success);
        element.DidNotReceive().SendKeys(Arg.Any<string>());
    }

    [TestMethod]
    public void Execute_EnterResolvesClearFlagFromItsCurrentFieldValue()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        CreateFlowBlock<StartFlowBlock>();
        var browserBlock = CreateFlowBlock<WebBrowserFlowBlock>();
        var browser = Substitute.For<WebBrowserBase>();
        browser.EnterTextForElement(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<WebEventSelectionMode>(), Arg.Any<bool>())
            .Returns(new WebBrowserActionResult { Success = true });
        browser.DOMContent.Returns("<input id='demo'>");
        typeof(WebBrowserFlowBlock)
            .GetField("_internalWebBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(browserBlock, browser);
        var block = CreateFlowBlock<WebEventFlowBlock>(browserBlock);
        block.WebBrowserEventType = WebEventFlowBlock.WebBrowserEventTypes.Enter;
        block.CSSSelector = "#demo";
        block.InputText = "New";
        block.WaitingTimeAfterExecution = 0;
        var clearFlag = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Boolean, "ClearDemoInput");
        clearFlag.StringValue = "false";
        block.SetPropertySelectedField(nameof(block.ClearExistingContent), clearFlag);
        var runtime = new FlowBloxUnitTestRuntime(project);

        Assert.IsTrue(block.Execute(runtime, null!));
        browser.Received(1).EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector, false);

        clearFlag.StringValue = "true";
        Assert.IsTrue(block.Execute(runtime, null!));
        browser.Received(1).EnterTextForElement("#demo", "New", WebEventSelectionMode.CssSelector, true);
        Assert.IsFalse(block.ClearExistingContent);
    }
}
