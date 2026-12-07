using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.ControlFlow;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Models.FlowBlocks.Web.InternalWebBrowser;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.Test.Runtime;
using FlowBloxTest.Services;
using Newtonsoft.Json;

namespace FlowBloxTest.FlowBlocks.Web;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.IntegrationTests)]
public sealed class WebClickAfterLoginIntegrationTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow("change", ">changed:1</output>")]
    [DataRow("delayed", ">delayed:1</output>")]
    [DataRow("navigate", "id=\"navigation-complete\"")]
    [DataRow("submit", "id=\"submission-complete\"")]
    public void ClickAfterLoginReturnsUpdatedDocumentWithoutDuplicateSubmission(string action, string expected)
    {
        if (Environment.GetEnvironmentVariable("FLOWBLOX_BROWSER_TESTS") != "1")
            Assert.Inconclusive("Set FLOWBLOX_BROWSER_TESTS=1 with Chrome and a matching ChromeDriver available.");

        using var server = new WebClickTestServer();
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        var options = FlowBloxOptions.GetOptionInstance().OptionCollection;
        options.TryGetValue(OptionsConstants.WebBrowserServiceName, out var previousService);
        options.TryGetValue(OptionsConstants.WebBrowserServiceSettings, out var previousSettings);
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        options[OptionsConstants.WebBrowserServiceName] = new OptionElement
        {
            Name = OptionsConstants.WebBrowserServiceName,
            Value = nameof(ChromeWebBrowser)
        };
        options[OptionsConstants.WebBrowserServiceSettings] = new OptionElement
        {
            Name = OptionsConstants.WebBrowserServiceSettings,
            Value = JsonConvert.SerializeObject(ChromeWebBrowserSettingsDto.CreateDefault())
        };
        try
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var browser = CreateFlowBlock<WebBrowserFlowBlock>(start);
            browser.Url = server.BaseUrl + "/login";
            var username = CreateFlowBlock<WebEventFlowBlock>(browser);
            username.CSSSelector = "#username";
            username.WebBrowserEventType = WebEventFlowBlock.WebBrowserEventTypes.Enter;
            username.InputText = "demouser";
            var password = CreateFlowBlock<WebEventFlowBlock>(username);
            password.CSSSelector = "#password";
            password.WebBrowserEventType = WebEventFlowBlock.WebBrowserEventTypes.Enter;
            password.InputText = "password";
            var login = CreateFlowBlock<WebEventFlowBlock>(password);
            login.CSSSelector = "#login";
            var pause = CreateFlowBlock<DelayFlowBlock>(login);
            pause.DelayMilliseconds = 1000;
            var click = CreateFlowBlock<WebEventFlowBlock>(pause);
            click.AssociatedWebBrowser = browser;
            click.CSSSelector = "#" + action;
            click.WaitingTimeAfterExecution = 300;
            var runtime = new FlowBloxUnitTestRuntime(project);
            var errors = new List<string>();
            runtime.LogMessageCreated += (_, message, level) =>
            {
                if (level == FlowBloxLogLevel.Error)
                    errors.Add(message);
            };

            runtime.Execute();

            Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
            StringAssert.Contains(click.ResultField.StringValue ?? string.Empty, expected);
            Assert.HasCount(1, server.Requests.Where(request => request.Method == "POST" && request.Path == "/session"));
            Assert.AreEqual(action == "submit" ? 1 : 0,
                server.Requests.Count(request => request.Method == "POST" && request.Path == "/submission"));
        }
        finally
        {
            if (previousService == null)
                options.Remove(OptionsConstants.WebBrowserServiceName);
            else
                options[OptionsConstants.WebBrowserServiceName] = previousService;

            if (previousSettings == null)
                options.Remove(OptionsConstants.WebBrowserServiceSettings);
            else
                options[OptionsConstants.WebBrowserServiceSettings] = previousSettings;

            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
        }
    }

}
