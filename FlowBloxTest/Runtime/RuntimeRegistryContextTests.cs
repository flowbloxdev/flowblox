using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Manager;

namespace FlowBloxTest.Runtime;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class RuntimeRegistryContextTests
{
    [TestMethod]
    [DataRow("initialization")]
    [DataRow("execution")]
    [DataRow("cleanup")]
    public void EditorTransactionCannotReplaceRuntimeGraph(string phase)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        options.InitDefaults(false);
        var protocolOption = options.GetOption(OptionsConstants.PathsDeepCopierProtocolDir);
        var previousProtocolDirectory = protocolOption.Value;
        var directory = Path.Combine(Path.GetTempPath(), "FlowBloxRegistryIsolation", Guid.NewGuid().ToString("N"));
        protocolOption.Value = directory;
        var manager = FlowBloxProjectManager.Instance;
        var previousProject = manager.ActiveProject;
        var project = new FlowBloxProject { ProjectName = "Runtime registry isolation" };
        manager.ActiveProject = project;
        var transaction = new PropertyViewTransactionManager();
        using var reached = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        Task? execution = null;
        try
        {
            Action pause = () =>
            {
                reached.Set();
                Assert.IsTrue(resume.Wait(TimeSpan.FromSeconds(10)));
            };
            var start = new RegistryContextStartFlowBlock { Name = "Start" };
            var format = new RegistryContextFormatFlowBlock
            {
                Name = "FormatInput",
                FormatExpression = "Project content"
            };
            project.FlowBloxRegistry.PostProcessFlowBlockCreated(format);
            project.FlowBloxRegistry.Register(start);
            project.FlowBloxRegistry.Register(format);
            format.ReferencedFlowBlocks.Add(start);
            if (phase == "initialization")
                start.DuringInitialization = pause;
            if (phase == "execution")
                start.DuringExecution = pause;
            var errors = new List<string>();
            using var runtime = new FlowBloxRuntime(project)
            {
                AutoRestart = false,
                StepwiseExecution = false,
                StepTimeunit = 0,
                DisableInterceptors = true
            };
            runtime.LogEntryCreated += (_, message, level, exception) =>
            {
                if (level == FlowBloxLogLevel.Error)
                    errors.Add(exception?.Message ?? message);
                if (phase == "cleanup" && message == "Runtime execution has finished.")
                    pause();
            };
            execution = Task.Run(runtime.Execute);
            Assert.IsTrue(reached.Wait(TimeSpan.FromSeconds(10)));

            var opened = transaction.Open(format);
            var working = (RegistryContextFormatFlowBlock)opened.TransientTarget;
            working.FormatExpression = "Uncommitted editor content";
            var copiedExecutionCount = working.ExecutionCount;
            var copiedFinishCount = working.FinishCount;
            Assert.AreSame(opened.Registry, FlowBloxRegistryProvider.GetRegistry());
            resume.Set();
            Assert.IsTrue(execution.Wait(TimeSpan.FromSeconds(10)));

            Assert.IsFalse(runtime.Aborted, string.Join(Environment.NewLine, errors));
            Assert.AreEqual(1, format.ExecutionCount);
            Assert.AreEqual(1, format.FinishCount);
            Assert.AreEqual(copiedExecutionCount, working.ExecutionCount);
            Assert.AreEqual(copiedFinishCount, working.FinishCount);
            Assert.AreEqual("Project content", format.GridElementResult.Results.Single().FieldValueMappings.Single().Value);
            Assert.AreSame(opened.Registry, FlowBloxRegistryProvider.GetRegistry());
        }
        finally
        {
            resume.Set();
            execution?.Wait(TimeSpan.FromSeconds(10));
            transaction.Cancel();
            manager.ActiveProject = previousProject;
            protocolOption.Value = previousProtocolDirectory;
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }
}
