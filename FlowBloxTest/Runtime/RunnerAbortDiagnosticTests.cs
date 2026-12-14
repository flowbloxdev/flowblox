using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Runner;
using FlowBlox.Core.Runner.Contracts;
using FlowBloxTest.FlowBlocks;

namespace FlowBloxTest.Runtime;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class RunnerAbortDiagnosticTests : FlowBloxTestsBase
{
    [TestMethod]
    public void PlainError_FollowingNotificationPreservesNullAbortExceptionAndFirstMessage()
    {
        var response = RunDeferredNotification(includeInitialException: false);

        Assert.IsFalse(response.Success);
        Assert.AreEqual(DeferredAbortNotificationFlowBlock.InitialMessage, response.AbortMessage);
        Assert.AreEqual(DeferredAbortNotificationFlowBlock.InitialMessage, response.ErrorMessage);
        Assert.IsNull(response.AbortException);
    }

    [TestMethod]
    public void ErrorWithException_FollowingNotificationPreservesOriginalAbortDiagnostic()
    {
        var response = RunDeferredNotification(includeInitialException: true);

        Assert.IsFalse(response.Success);
        Assert.AreEqual(DeferredAbortNotificationFlowBlock.InitialMessage, response.AbortMessage);
        Assert.IsNotNull(response.AbortException);
        StringAssert.Contains(response.AbortException, DeferredAbortNotificationFlowBlock.InitialDiagnostic);
        Assert.IsFalse(response.AbortException.Contains(DeferredAbortNotificationFlowBlock.NotificationDiagnostic, StringComparison.Ordinal));
    }

    private RunnerResponse RunDeferredNotification(bool includeInitialException)
    {
        var directory = Path.Combine(Path.GetTempPath(), "FlowBloxAbortDiagnostics-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        try
        {
            var project = new FlowBloxProject { ProjectName = "Deferred abort diagnostic test" };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var start = CreateFlowBlock<StartFlowBlock>();
            var block = CreateFlowBlock<DeferredAbortNotificationFlowBlock>(start);
            block.IncludeInitialException = includeInitialException;
            var projectFile = Path.Combine(directory, "deferred-abort.fbprj");
            project.Save(projectFile);

            return FlowBloxProjectRunner.Run(new RunnerRequest
            {
                ProjectFile = projectFile,
                EnableAppNotifications = false
            });
        }
        finally
        {
            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
            Directory.Delete(directory, recursive: true);
        }
    }
}
