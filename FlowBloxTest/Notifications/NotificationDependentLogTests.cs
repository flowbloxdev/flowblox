using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.Selection;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Models.FlowBlocks.WebBrowser;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBloxTest.FlowBlocks;
using NSubstitute;
using OpenQA.Selenium;
using FlowBlox.Core.Models.FlowBlocks.AIRemote;
using FlowBlox.Core.Models.FlowBlocks.Authorization;
using FlowBloxTest.Services;

namespace FlowBloxTest.Notifications;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class NotificationDependentLogTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow(NotificationType.None)]
    [DataRow(NotificationType.Warning)]
    [DataRow(NotificationType.Error)]
    public void Details_RespectTheOverrideAndPreserveExceptionWithoutCreatingNotifications(NotificationType level)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = CreateFlowBlock<StartFlowBlock>();
        var notification = BaseFlowBlock.BaseFlowBlockNotifications.PreconditionsNotMet;
        block.OverrideNotificationType(notification, level);
        var notifications = 0;
        block.OnWarn += (_, _) => notifications++;
        block.OnError += (_, _) => notifications++;
        var exception = new InvalidOperationException("Demo diagnostic detail.");
        var runtime = new TransientRuntime(project);
        var entries = new List<(string Message, FlowBloxLogLevel Level, Exception? Exception)>();
        runtime.LogEntryCreated += (_, message, severity, error) => entries.Add((message, severity, error));

        block.ReportNotificationDetails(runtime, notification, "Demo operation details.", exception);

        Assert.AreEqual(0, notifications);
        Assert.AreEqual(level == NotificationType.None ? 0 : 1, entries.Count);
        if (level != NotificationType.None)
        {
            Assert.AreEqual(level == NotificationType.Error ? FlowBloxLogLevel.Error : FlowBloxLogLevel.Warning, entries[0].Level);
            Assert.AreEqual("Demo operation details.", entries[0].Message);
            Assert.AreSame(exception, entries[0].Exception);
        }
    }

    [TestMethod]
    [DataRow(NotificationType.None)]
    [DataRow(NotificationType.Warning)]
    [DataRow(NotificationType.Error)]
    public void RegexNoMatch_DetailAndNotificationUseTheSameConfiguredLevel(NotificationType level)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var start = CreateFlowBlock<StartFlowBlock>();
        var block = CreateFlowBlock<RegexSelectorFlowBlock>(start);
        block.InputField = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Text, "DemoText");
        block.InputField.StringValue = "Demo text";
        block.RegularExpression = "[0-9]+";
        block.OverrideNotificationType(RegexSelectorFlowBlock.RegexSelectorNotifications.ReturnedNoMatches, level);
        var runtime = new TransientRuntime(project);
        var levels = CaptureProblemLevels(runtime);

        block.Execute(runtime, null!);

        Assert.AreEqual(level == NotificationType.None ? 0 : 1, levels.Count);
        Assert.IsTrue(levels.All(severity => severity ==
            (level == NotificationType.Error ? FlowBloxLogLevel.Error : FlowBloxLogLevel.Warning)));
    }

    [TestMethod]
    [DataRow(NotificationType.None, true)]
    [DataRow(NotificationType.None, false)]
    [DataRow(NotificationType.Warning, true)]
    [DataRow(NotificationType.Warning, false)]
    [DataRow(NotificationType.Error, true)]
    [DataRow(NotificationType.Error, false)]
    public void WebActionFailure_ReportsOnceWithAndWithoutExceptionDetails(
        NotificationType level,
        bool includeException)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        CreateFlowBlock<StartFlowBlock>();
        var browserBlock = CreateFlowBlock<WebBrowserFlowBlock>();
        var browser = Substitute.For<WebBrowserBase>();
        browser.ClearElement("#demo", WebEventSelectionMode.CssSelector)
            .Returns(new WebBrowserActionResult
            {
                Success = false,
                Status = WebBrowserActionStatus.ElementNotApplicable,
                Exception = includeException ? new InvalidElementStateException("Demo input is read-only.") : null
            });
        typeof(WebBrowserFlowBlock)
            .GetField("_internalWebBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(browserBlock, browser);
        var block = CreateFlowBlock<WebEventFlowBlock>(browserBlock);
        block.WebBrowserEventType = WebEventFlowBlock.WebBrowserEventTypes.Clear;
        block.CSSSelector = "#demo";
        block.WaitingTimeAfterExecution = 0;
        block.OverrideNotificationType(WebBrowserActionStatus.ElementNotApplicable, level);
        var runtime = new TransientRuntime(project);
        var levels = CaptureProblemLevels(runtime);

        block.Execute(runtime, null!);

        Assert.AreEqual(level == NotificationType.None ? 0 : 1, levels.Count);
        Assert.IsTrue(levels.All(severity => severity ==
            (level == NotificationType.Error ? FlowBloxLogLevel.Error : FlowBloxLogLevel.Warning)));
    }

    [TestMethod]
    [DataRow(NotificationType.None)]
    [DataRow(NotificationType.Warning)]
    [DataRow(NotificationType.Error)]
    public void AIProviderFailure_OnlyTheCallingBlocksNotificationControlsRuntimeDiagnostics(NotificationType level)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var start = CreateFlowBlock<StartFlowBlock>();
        var block = CreateFlowBlock<AIPromptFlowBlock>(start);
        var exception = new InvalidOperationException("Demo provider failure.");
        block.Provider = new TransportFailureTestProvider
        {
            Failure = exception,
            FailuresRemaining = 1
        };
        block.PromptTemplate = "Demo prompt";
        block.OverrideNotificationType(AIPromptFlowBlock.AIPromptNotifications.AIPromptExecutionFailed, level);
        var runtime = new TransientRuntime(project);
        var entries = new List<(FlowBloxLogLevel Level, Exception? Exception)>();
        runtime.LogEntryCreated += (_, message, severity, error) =>
        {
            if (error != null || message.Contains("AI prompt execution failed.", StringComparison.Ordinal))
                entries.Add((severity, error));
        };

        block.Execute(runtime, null!);

        Assert.AreEqual(level == NotificationType.None ? 0 : 1, entries.Count);
        Assert.IsTrue(entries.All(entry => ReferenceEquals(exception, entry.Exception)));
        Assert.IsTrue(entries.All(entry => entry.Level ==
            (level == NotificationType.Error ? FlowBloxLogLevel.Error : FlowBloxLogLevel.Warning)));
    }

    [TestMethod]
    [DataRow(NotificationType.None)]
    [DataRow(NotificationType.Warning)]
    [DataRow(NotificationType.Error)]
    public void OAuthFailure_DoesNotRaiseAnUnexpectedErrorAfterTheScopedNotification(NotificationType level)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = CreateFlowBlock<OAuthFlowBlock>(CreateFlowBlock<StartFlowBlock>());
        block.TokenEndpoint = "invalid-relative-uri";
        block.ClientId = "demo-client";
        block.ClientSecret = "demo-value";
        block.OverrideNotificationType(OAuthFlowBlock.OAuthNotifications.AuthorizationFailed, level);
        var runtime = new TransientRuntime(project);
        var levels = CaptureProblemLevels(runtime);

        block.Execute(runtime, null!);

        Assert.AreEqual(level == NotificationType.None ? 0 : 1, levels.Count);
        Assert.IsTrue(levels.All(severity => severity ==
            (level == NotificationType.Error ? FlowBloxLogLevel.Error : FlowBloxLogLevel.Warning)));
    }

    private static List<FlowBloxLogLevel> CaptureProblemLevels(BaseRuntime runtime)
    {
        var levels = new List<FlowBloxLogLevel>();
        runtime.LogEntryCreated += (_, _, severity, _) =>
        {
            if (severity == FlowBloxLogLevel.Warning || severity == FlowBloxLogLevel.Error)
                levels.Add(severity);
        };
        return levels;
    }
}
