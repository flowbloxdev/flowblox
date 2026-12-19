using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Interceptors;
using FlowBlox.Core.Models.FlowBlocks.Calculation;
using FlowBlox.Core.Models.FlowBlocks.AIRemote;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime.Debugging;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.DistributedData;
using FlowBlox.Test.Runtime;

namespace FlowBloxTest.Notifications
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class NotificationOverrideTests
    {
        [TestMethod]
        public void DailyMailReportExample_LoadsWithNotificationOverride()
        {
            var file = DistributedDataCatalog.ResolvePath("example_project", "Daily-Mail-Report.fbprj");
            Assert.IsNotNull(file);

            var project = FlowBloxProject.FromJsonContents(File.ReadAllText(file), null);

            var prompt = project.FlowBlocks.OfType<AIPromptFlowBlock>().Single(x => x.HasOverriddenNotifications);
            var entry = prompt.OverriddenNotificationEntries.Single();
            Assert.HasCount(1, entry.Overrides);
            Assert.AreEqual(NotificationType.Error, entry.Overrides[(long)AIPromptFlowBlock.AIPromptNotifications.AIPromptExecutionFailed]);
        }

        [TestMethod]
        [DataRow(MathFlowBlock.MathFlowBlockNotifications.ExpressionEmpty, NotificationType.Error, true)]
        [DataRow(MathFlowBlock.MathFlowBlockNotifications.EvaluationFailed, NotificationType.Warning, true)]
        [DataRow(MathFlowBlock.MathFlowBlockNotifications.ExpressionEmpty, NotificationType.None, true)]
        [DataRow(MathFlowBlock.MathFlowBlockNotifications.EvaluationFailed, NotificationType.Error, false)]
        [DataRow(MathFlowBlock.MathFlowBlockNotifications.EvaluationFailed, NotificationType.Warning, false)]
        public void CreateNotification_AppliesOverrideToEventsDebuggerAndRuntime(
            MathFlowBlock.MathFlowBlockNotifications notification,
            NotificationType notificationType,
            bool report)
        {
            var project = new FlowBloxProject();
            project.FlowBloxRegistry.RegisterFlowBlock(new StartFlowBlock { Name = "Start" });
            using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
            using var runtime = new FlowBloxUnitTestRuntime(project);
            runtime.StopOnWarning = true;
            runtime.ExternalDebuggingInformation = new RuntimeExternalDebuggingInformation();

            var block = new MathFlowBlock();
            block.OverrideNotificationType(notification, notificationType);
            var events = new List<(NotificationType Type, string Message)>();
            block.OnWarn += (_, message) => events.Add((NotificationType.Warning, message));
            block.OnError += (_, message) => events.Add((NotificationType.Error, message));

            var debugger = runtime.Interceptors.OfType<RuntimeDebuggingInterceptor>().Single();
            debugger.NotifyBeforeRuntimeStarted();
            var reportCount = 0;
            runtime.LogEntryCreated += (_, _, _, _) => reportCount++;
            var exception = new InvalidOperationException("Detailed problem with the configured calculation.");

            block.CreateNotification(runtime, notification, exception, report: report);

            debugger.NotifyRuntimeFinished();
            var result = runtime.GetDebuggingResult();
            Assert.AreEqual(notificationType == NotificationType.Error, runtime.Aborted);
            Assert.AreEqual(notificationType == NotificationType.Warning, runtime.Pause);
            Assert.HasCount(notificationType == NotificationType.Error ? 1 : 0, result.ErrorNotifications);
            Assert.HasCount(notificationType == NotificationType.Warning ? 1 : 0, result.WarningNotifications);
            Assert.AreEqual(report && notificationType != NotificationType.None ? 1 : 0, reportCount);
            if (notificationType == NotificationType.None)
            {
                Assert.IsEmpty(events);
                return;
            }

            var expectedMessage = notification.GetDisplayName();
            Assert.AreEqual((notificationType, expectedMessage), events.Single());
            var captured = result.WarningNotifications.Concat(result.ErrorNotifications).Single();
            Assert.AreEqual(expectedMessage, captured.Message);
            Assert.AreEqual(exception.ToString(), captured.Exception);
        }
    }
}
