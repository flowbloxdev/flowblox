using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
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

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ChildAbortForwardsItsOriginalExceptionThroughTwoParents(bool includeException)
    {
        const string failureMessage = "An unexpected error has occurred.";
        const string exceptionDetails = "System.Net.Sockets.SocketException (10061): Connection refused.";
        const string laterException = "A later runner error.";
        var response = new RunnerResponse
        {
            AbortMessage = failureMessage,
            AbortException = includeException ? exceptionDetails : null,
            Exception = laterException
        };

        foreach (var projectContext in new[] { "Child project 'Leaf'", "Child project 'Intermediate'" })
        {
            var project = new FlowBloxProject();
            project.FlowBloxRegistry.RegisterFlowBlock(new StartFlowBlock { Name = "Start" });
            using var registry = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
            using var runtime = new TransientRuntime(project);
            var errors = new List<(string Message, Exception? Exception)>();
            var logMessages = new List<string>();
            runtime.LogMessageCreated += (_, message, _) => logMessages.Add(message);
            runtime.LogEntryCreated += (_, message, level, exception) =>
            {
                if (level == FlowBloxLogLevel.Error)
                    errors.Add((message, exception));
            };

            var expectedMessage = $"{projectContext}: {response.AbortMessage}";
            ExecuteProjectFlowBlock.ReportChildFailure(runtime, projectContext, response);

            Assert.AreEqual(expectedMessage, errors[0].Message);
            Assert.AreEqual(includeException ? exceptionDetails : null, errors[0].Exception?.ToString());
            Assert.AreEqual(includeException ? 1 : 0, logMessages.Count(message => message.Contains(exceptionDetails, StringComparison.Ordinal)));
            response = new RunnerResponse
            {
                AbortMessage = errors[0].Message,
                AbortException = errors[0].Exception?.ToString()
            };
        }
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
