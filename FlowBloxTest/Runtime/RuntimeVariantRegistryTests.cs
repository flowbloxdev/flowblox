using FlowBlox.Core.Enums;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Provider.Registry;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Test.Runtime;

namespace FlowBloxTest.Runtime;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class RuntimeVariantRegistryTests
{
    private FlowBloxProject? _previousProject;
    private FlowBloxProject _project = null!;
    private RegistryContextStartFlowBlock _start = null!;
    private RegistryContextFormatFlowBlock _format = null!;
    private FieldElement _projectInput = null!;
    private FieldElement _workingInput = null!;
    private FlowBloxRegistry _workingRegistry = null!;
    private FlowBloxRegistry? _nestedRegistry;
    private string? _previousInputDirectory;
    private string _inputDirectory = null!;

    [TestInitialize]
    public void Initialize()
    {
        FlowBloxOptions.GetOptionInstance().InitDefaults(false);
        var inputOption = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir);
        _previousInputDirectory = inputOption.PersistentValue;
        _inputDirectory = Path.Combine(Path.GetTempPath(), "FlowBloxRuntimeVariants", Guid.NewGuid().ToString("N"));
        inputOption.PersistentValue = _inputDirectory;
        _previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        _project = new FlowBloxProject { ProjectName = "Runtime variants" };
        FlowBloxProjectManager.Instance.ActiveProject = _project;
        _start = new RegistryContextStartFlowBlock { Name = "Start" };
        _format = new RegistryContextFormatFlowBlock { Name = "Format", FormatExpression = "$User::Input" };
        _format.ReferencedFlowBlocks.Add(_start);
        _project.FlowBloxRegistry.PostProcessFlowBlockCreated(_format);
        _project.FlowBloxRegistry.Register(_start);
        _project.FlowBloxRegistry.Register(_format);
        _projectInput = _project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Input, FieldTypes.Text, "Input");
        _projectInput.IsRequiredAtRuntimeStartup = true;
        _workingRegistry = FlowBloxRegistryProvider.OpenTransaction(detached: true);
        _workingInput = CopyInput("Working input");
        _workingRegistry.ReplaceRef(_projectInput, _workingInput);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_nestedRegistry != null && FlowBloxRegistryProvider.IsTransactionActive(_nestedRegistry))
            FlowBloxRegistryProvider.CancelTransaction(_nestedRegistry);
        if (_workingRegistry != null && FlowBloxRegistryProvider.IsTransactionActive(_workingRegistry))
            FlowBloxRegistryProvider.CancelTransaction(_workingRegistry);
        FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir).PersistentValue = _previousInputDirectory;
        FlowBloxProjectManager.Instance.ActiveProject = _previousProject;
        if (Directory.Exists(_inputDirectory))
            Directory.Delete(_inputDirectory, true);
    }

    [TestMethod]
    public void UnitTestRuntimePreservesWorkingInputsWhenAnotherDialogOpens()
    {
        using var runtime = new FlowBloxUnitTestRuntime(_project);
        OpenNestedDialog();

        runtime.Execute();

        Assert.AreEqual("Working input", _format.GridElementResult.Results.Single().FieldValueMappings.Single().Value);
        Assert.AreSame(_nestedRegistry, FlowBloxRegistryProvider.GetRegistry());
        Assert.IsTrue(string.IsNullOrEmpty(_projectInput.StringValue));
    }

    [TestMethod]
    public void TransientLifecycleAndChildTasksUseTheCapturedWorkingRegistry()
    {
        FlowBloxRegistry? initializedRegistry = null;
        FlowBloxRegistry? childTaskRegistry = null;
        FlowBloxRegistry? finishedRegistry = null;
        _start.DuringInitialization = () =>
        {
            initializedRegistry = FlowBloxRegistryProvider.GetRegistry();
            childTaskRegistry = Task.Run(FlowBloxRegistryProvider.GetRegistry).GetAwaiter().GetResult();
        };
        _start.DuringFinish = () => finishedRegistry = FlowBloxRegistryProvider.GetRegistry();
        using var runtime = new TransientRuntime(_project);
        OpenNestedDialog();

        runtime.InitializeRuntime(new List<BaseFlowBlock> { _start, _format });
        Assert.AreSame(_nestedRegistry, FlowBloxRegistryProvider.GetRegistry());
        runtime.ShutdownRuntime(new List<BaseFlowBlock> { _start, _format });

        Assert.AreSame(_workingRegistry, initializedRegistry);
        Assert.AreSame(_workingRegistry, childTaskRegistry);
        Assert.AreSame(_workingRegistry, finishedRegistry);
        Assert.AreSame(_nestedRegistry, FlowBloxRegistryProvider.GetRegistry());
    }

    [TestMethod]
    public async Task TestExecutorKeepsItsWorkingRegistryAcrossInitializationAsyncExecutionAndShutdown()
    {
        FlowBloxRegistry? initializedRegistry = null;
        FlowBloxRegistry? finishedRegistry = null;
        _start.DuringInitialization = () => initializedRegistry = FlowBloxRegistryProvider.GetRegistry();
        _format.DuringFinish = () => finishedRegistry = FlowBloxRegistryProvider.GetRegistry();
        var definition = new FlowBloxTestDefinition { Name = "Working input validation" };
        new FlowBloxTestDefinitionSynchronizer().Synchronize(definition, _format);
        definition.Entries.Single(entry => entry.FlowBlock == _format).Execute = true;
        var inputConfiguration = definition.Entries.Single(entry => entry.FlowBlock == null)
            .FlowBloxTestConfigurations.Single(configuration => configuration.FieldElement == _workingInput);
        inputConfiguration.SelectionMode = FlowBloxTestConfigurationSelectionMode.UserInput;
        inputConfiguration.UserInput = "Scoped test input";
        var resultConfiguration = definition.Entries.Single(entry => entry.FlowBlock == _format)
            .FlowBloxTestConfigurations.Single(configuration => configuration.FieldElement == _format.ResultField);
        resultConfiguration.SelectionMode = FlowBloxTestConfigurationSelectionMode.UserInput_ExpectedValue;
        resultConfiguration.UserInput = "Scoped test input";
        var executor = new FlowBloxTestExecutor();
        OpenNestedDialog();
        executor.Initialize(definition, _format);
        try
        {
            Assert.IsTrue((await executor.ExecuteTestAsync()).Success);
        }
        finally
        {
            executor.Shutdown();
        }

        Assert.AreEqual("Scoped test input", _format.GridElementResult.Results.Single().FieldValueMappings.Single().Value);
        Assert.AreSame(_workingRegistry, initializedRegistry);
        Assert.AreSame(_workingRegistry, finishedRegistry);
        Assert.AreSame(_nestedRegistry, FlowBloxRegistryProvider.GetRegistry());
        Assert.IsTrue(string.IsNullOrEmpty(_projectInput.StringValue));
    }

    [TestMethod]
    public void RegularRuntimeUsesItsProjectEvenWhenConstructedInsideADialogTransaction()
    {
        _projectInput.StringValue = "Project input";
        OpenNestedDialog();
        _nestedRegistry!.ReplaceRef(_start, new RegistryContextStartFlowBlock { Name = "Editor start" });
        using var runtime = new FlowBloxRuntime(_project)
        {
            AutoRestart = false,
            StepwiseExecution = false,
            StepTimeunit = 0,
            DisableInterceptors = true
        };

        runtime.Execute();

        Assert.IsFalse(runtime.Aborted);
        Assert.AreSame(_start, runtime.StartFlowBlock);
        Assert.AreEqual("Project input", _format.GridElementResult.Results.Single().FieldValueMappings.Single().Value);
        Assert.AreSame(_nestedRegistry, FlowBloxRegistryProvider.GetRegistry());
    }

    private void OpenNestedDialog()
    {
        _nestedRegistry = FlowBloxRegistryProvider.OpenTransaction(detached: true);
        _nestedRegistry.ReplaceRef(_workingInput, CopyInput(string.Empty));
    }

    private static FieldElement CopyInput(string value)
    {
        return new FieldElement(FieldTypes.Text)
        {
            Name = "Input",
            UserField = true,
            UserFieldType = UserFieldTypes.Input,
            IsRequiredAtRuntimeStartup = true,
            StringValue = value
        };
    }
}
