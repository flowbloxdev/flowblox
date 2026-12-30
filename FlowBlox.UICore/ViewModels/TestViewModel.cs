using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Events;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Provider.Registry;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Events;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels.TestView;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace FlowBlox.UICore.ViewModels
{
    public sealed class TestViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly Action<Action> _dispatch;
        private readonly Action<string>? _openFile;
        private bool _disposed;
        private bool _running;
        private readonly IFlowBloxMessageBoxService _messageBoxService;
        private readonly ITestDefinitionDialogs? _dialogs;
        private readonly IRuntimeStateService? _runtimeStateService;
        private readonly FlowBloxTestDefinitionLatestFlowBlockResolver _targetResolver;
        private readonly List<TestCaseEntryViewModel> _selectedEntries = new();
        private readonly HashSet<FlowBloxTestDefinition> _subscribedTestDefinitions = new();
        private FlowBloxProject? _project;
        private FlowBloxRegistry? _registry;
        private bool _isReadOnly;
        private string _summaryText = string.Empty;

        public ObservableCollection<TestCaseEntryViewModel> TestCases { get; } = new();

        public RelayCommand CreateCommand { get; }
        public RelayCommand EditCommand { get; }
        public RelayCommand DeleteCommand { get; }
        public RelayCommand RunCommand { get; }
        public RelayCommand OpenProtocolCommand { get; }
        public RelayCommand ResetStatusCommand { get; }

        public bool IsReadOnly
        {
            get => _isReadOnly;
            private set
            {
                if (_isReadOnly == value)
                    return;

                _isReadOnly = value;
                OnPropertyChanged();
                InvalidateCommands();
            }
        }

        public string SummaryText
        {
            get => _summaryText;
            private set
            {
                if (_summaryText == value)
                    return;

                _summaryText = value;
                OnPropertyChanged();
            }
        }

        public bool HasTestCases => TestCases.Count > 0;

        public TestViewModel() : this(null)
        {
        }

        public TestViewModel(Action<string>? openFile, Action<Action>? dispatch = null, ITestDefinitionDialogs? dialogs = null)
        {
            _dispatch = dispatch ?? Shared.Utilities.UiDispatch.Capture();
            _openFile = openFile;
            _messageBoxService = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>();
            _dialogs = dialogs ?? FlowBloxServiceLocator.Instance.GetService<ITestDefinitionDialogs>();
            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            _targetResolver = new FlowBloxTestDefinitionLatestFlowBlockResolver();

            CreateCommand = new RelayCommand(CreateTestCase, CanCreateTestCase);
            EditCommand = new RelayCommand(EditTestCase, CanEditTestCase);
            DeleteCommand = new RelayCommand(DeleteTestCases, CanDeleteTestCases);
            RunCommand = new RelayCommand(RunSelectedOrAllTestsAsync, CanRunTests);
            OpenProtocolCommand = new RelayCommand(OpenProtocol, CanOpenProtocol);
            ResetStatusCommand = new RelayCommand(ResetStatus, CanResetStatus);

            FlowBloxProjectManager.Instance.ProjectChanged += ProjectManager_ProjectChanged;
            if (_runtimeStateService != null)
            {
                _runtimeStateService.StateChanged += RuntimeStateService_StateChanged;
                SetProjectEditingReadOnly(_runtimeStateService.IsRuntimeActive || _runtimeStateService.IsExternalProjectEditActive);
            }

            RebindAndRefresh();
        }

        public void AfterProjectFullyInitialized() => RebindAndRefresh();

        public void SetProjectEditingReadOnly(bool isReadOnly) => IsReadOnly = isReadOnly;

        private void RuntimeStateService_StateChanged(object? sender, RuntimeStateChangedEventArgs e)
            => Dispatch(() => SetProjectEditingReadOnly(e.IsRuntimeActive || e.IsExternalProjectEditActive));

        public void UpdateSelection(IEnumerable<TestCaseEntryViewModel> selectedEntries)
        {
            _selectedEntries.Clear();
            foreach (var entry in selectedEntries ?? Enumerable.Empty<TestCaseEntryViewModel>())
            {
                if (entry != null)
                    _selectedEntries.Add(entry);
            }

            foreach (var row in TestCases)
            {
                row.IsSelected = _selectedEntries.Contains(row);
            }

            InvalidateCommands();
        }

        private void ProjectManager_ProjectChanged(object? sender, ProjectChangedEventArgs e)
            => RebindAndRefresh();

        private void RebindAndRefresh()
        {
            Unsubscribe();

            _project = FlowBloxProjectManager.Instance.ActiveProject;
            _registry = _project?.FlowBloxRegistry;
            if (_registry != null)
            {
                _registry.OnManagedObjectAdded += Registry_OnManagedObjectAdded;
                _registry.OnManagedObjectRemoved += Registry_OnManagedObjectRemoved;
                foreach (var testDefinition in _registry.GetManagedObjects<FlowBloxTestDefinition>())
                    SubscribeTestDefinitionChanged(testDefinition);
            }

            Refresh();
        }

        private void Registry_OnManagedObjectAdded(ManagedObjectAddedEventArgs eventArgs)
        {
            if (eventArgs?.AddedObject is not FlowBloxTestDefinition testDefinition)
                return;

            SubscribeTestDefinitionChanged(testDefinition);
            Dispatch(Refresh);
        }

        private void Registry_OnManagedObjectRemoved(ManagedObjectRemovedEventArgs eventArgs)
        {
            if (eventArgs?.RemovedObject is not FlowBloxTestDefinition testDefinition)
                return;

            UnsubscribeTestDefinitionChanged(testDefinition);
            Dispatch(Refresh);
        }

        private void SubscribeTestDefinitionChanged(FlowBloxTestDefinition testDefinition)
        {
            if (testDefinition == null || !_subscribedTestDefinitions.Add(testDefinition))
                return;

            testDefinition.ComponentChanged += TestDefinition_ComponentChanged;
        }

        private void UnsubscribeTestDefinitionChanged(FlowBloxTestDefinition testDefinition)
        {
            if (testDefinition == null || !_subscribedTestDefinitions.Remove(testDefinition))
                return;

            testDefinition.ComponentChanged -= TestDefinition_ComponentChanged;
        }

        private void TestDefinition_ComponentChanged(object? sender, EventArgs e)
            => Dispatch(Refresh);

        private void Refresh()
        {
            if (!EnsureBoundToActiveProject())
                return;

            var previouslySelectedDefinitions = _selectedEntries
                .Select(x => x.TestDefinition)
                .Where(x => x != null)
                .ToHashSet();

            var currentState = TestCases.ToDictionary(
                x => x.TestDefinition,
                x => new TestCaseSnapshot(x.Status, x.ProtocolPath));

            TestCases.Clear();
            _selectedEntries.Clear();

            if (_registry != null)
            {
                var allTests = _registry.GetManagedObjects<FlowBloxTestDefinition>()
                    .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();

                foreach (var testDefinition in allTests)
                {
                    var row = new TestCaseEntryViewModel(testDefinition)
                    {
                        Name = testDefinition.Name ?? string.Empty,
                        RequiredForExecution = testDefinition.RequiredForExecution,
                        RequiredFor = BuildRequiredForText(testDefinition),
                        DefinedAt = BuildDefinedAtText(testDefinition)
                    };

                    if (currentState.TryGetValue(testDefinition, out var snapshot))
                    {
                        row.Status = snapshot.Status;
                        row.ProtocolPath = snapshot.ProtocolPath;
                    }

                    if (previouslySelectedDefinitions.Contains(testDefinition))
                    {
                        row.IsSelected = true;
                        _selectedEntries.Add(row);
                    }

                    TestCases.Add(row);
                }
            }

            UpdateSummary();
            OnPropertyChanged(nameof(HasTestCases));
            InvalidateCommands();
        }

        private bool EnsureBoundToActiveProject()
        {
            var activeProject = FlowBloxProjectManager.Instance.ActiveProject;
            if (ReferenceEquals(_project, activeProject) &&
                ReferenceEquals(_registry, activeProject?.FlowBloxRegistry))
            {
                return true;
            }

            RebindAndRefresh();
            return false;
        }

        private string BuildRequiredForText(FlowBloxTestDefinition testDefinition)
        {
            if (_registry == null || testDefinition == null || !testDefinition.RequiredForExecution)
                return TestTexts.Get("Text_None");

            var requiredFlowBlocks = _registry.GetFlowBlocks()
                .Where(x => x.TestDefinitions.Contains(testDefinition))
                .Select(x => x.Name)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            if (requiredFlowBlocks.Count == 0)
                return TestTexts.Get("Text_None");

            return string.Join(", ", requiredFlowBlocks);
        }

        private static string BuildDefinedAtText(FlowBloxTestDefinition testDefinition)
        {
            if (testDefinition?.Entries == null)
                return TestTexts.Get("Text_None");

            var flowBlockNames = testDefinition.Entries
                .Where(x => x.FlowBlock != null)
                .Select(x => x.FlowBlock.Name)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            if (flowBlockNames.Count == 0)
                return TestTexts.Get("Text_None");

            return string.Join(", ", flowBlockNames);
        }

        private async void CreateTestCase()
        {
            var registry = _registry;
            if (registry == null || _dialogs == null || IsReadOnly)
                return;

            if (!HasValidStartFlowChain())
            {
                await _messageBoxService.ShowMessageBoxAsync(
                    TestTexts.Get("Message_CreateBlockedMissingFlowChain_Description"),
                    TestTexts.Get("Message_CreateBlockedMissingFlowChain_Title"),
                    FlowBloxMessageBoxTypes.Warning);
                return;
            }

            var newTestDefinition = new FlowBloxTestDefinition();
            registry.PostProcessManagedObjectCreated(newTestDefinition);

            var startFlowBlock = registry.GetStartFlowBlock();
            if (startFlowBlock == null)
                return;

            var latestFlowBlock = registry.GetFlowBlocksRecursiveOrderedByExecutionFlow(startFlowBlock).Last();
            var result = await _dialogs.EditTestAsync(newTestDefinition, latestFlowBlock);
            if (result && !_disposed && !IsReadOnly && ReferenceEquals(registry, _registry))
                registry.RegisterManagedObject(newTestDefinition);
        }

        private bool CanCreateTestCase() => !IsReadOnly && _dialogs != null;

        private async void EditTestCase()
        {
            if (_dialogs == null)
                return;

            if (!HasValidStartFlowChain())
            {
                await _messageBoxService.ShowMessageBoxAsync(
                    TestTexts.Get("Message_EditBlockedMissingFlowChain_Description"),
                    TestTexts.Get("Message_EditBlockedMissingFlowChain_Title"),
                    FlowBloxMessageBoxTypes.Warning);
                return;
            }

            if (_selectedEntries.Count != 1)
                return;

            var selectedTest = _selectedEntries[0].TestDefinition;
            if (selectedTest == null)
                return;

            await _dialogs.EditTestAsync(selectedTest, currentFlowBlock: null);
        }

        private bool CanEditTestCase()
            => _dialogs != null && _selectedEntries.Count == 1
               && _selectedEntries[0].TestDefinition != null;

        private async void DeleteTestCases()
        {
            var registry = _registry;
            if (registry == null || _dialogs == null || IsReadOnly)
                return;

            var targets = ResolveSelectionOrAll();
            if (targets.Count == 0)
                return;

            var definitions = targets.Select(x => x.TestDefinition).Where(x => x != null).Cast<object>().ToList();
            var report = FlowBloxDeletionHelper.Analyze(registry, definitions);
            if (!await _dialogs.ConfirmDeleteAsync(report) || _disposed || IsReadOnly || !ReferenceEquals(registry, _registry))
                return;

            foreach (var target in targets)
                DeleteProtocolFile(target);

            var action = FlowBloxDeletionHelper.CreateAction(registry, report);
            action.Invoke();
            FlowBloxServiceLocator.Instance.GetService<FlowBlox.Core.Interfaces.IFlowBloxActionHistoryService>()?.RegisterAction(action);
        }

        private bool CanDeleteTestCases()
            => !IsReadOnly && _dialogs != null && ResolveSelectionOrAll().Count > 0;

        private bool HasValidStartFlowChain()
        {
            if (_registry == null)
                return false;

            var startFlowBlock = _registry.GetStartFlowBlock();
            return startFlowBlock != null && startFlowBlock.GetNextFlowBlocks().Any();
        }

        private async void RunSelectedOrAllTestsAsync()
        {
            if (IsReadOnly || _running)
                return;

            var targets = ResolveSelectionOrAll();
            if (targets.Count == 0)
                return;

            _running = true;
            foreach (var target in targets)
            {
                target.Status = TestCaseStatus.Running;
                DeleteProtocolFile(target);
            }

            UpdateSummary();
            InvalidateCommands();

            try
            {
                foreach (var target in targets)
                {
                    if (_disposed || !TestCases.Contains(target))
                        break;

                    var executionResult = await ExecuteTestAsync(target.TestDefinition);
                    if (_disposed || !TestCases.Contains(target))
                        break;

                    target.Status = executionResult.Success ? TestCaseStatus.Succeeded : TestCaseStatus.Failed;
                    target.ProtocolPath = executionResult.ProtocolPath;
                    UpdateSummary();
                }
            }
            finally
            {
                _running = false;
                InvalidateCommands();
            }
        }

        private bool CanRunTests()
            => !IsReadOnly && !_running && TestCases.Count > 0;

        private async Task<TestExecutionResult> ExecuteTestAsync(FlowBloxTestDefinition testDefinition)
        {
            if (testDefinition == null)
                return new TestExecutionResult(false, null);

            var logs = new List<(DateTime Timestamp, FlowBloxLogLevel Level, string Message)>();
            var testExecutor = new FlowBloxTestExecutor();
            FlowBloxTestResult? testResult = null;
            BaseRuntime? runtime = null;

            try
            {
                testExecutor.Initialize(testDefinition, currentFlowBlock: null);
                runtime = testExecutor.GetRuntime();
                runtime.LogMessageCreated += Runtime_LogMessageCreated;
                testResult = await testExecutor.ExecuteTestAsync();
            }
            catch (Exception ex)
            {
                logs.Add((DateTime.Now, FlowBloxLogLevel.Error, ex.ToString()));
            }
            finally
            {
                if (runtime != null)
                    runtime.LogMessageCreated -= Runtime_LogMessageCreated;

                try
                {
                    testExecutor.Shutdown();
                }
                catch (Exception ex)
                {
                    FlowBloxLogManager.Instance.GetLogger().Error(
                        "Failed to shut down the test executor after running a test from the test view.",
                        ex);
                }
            }

            var protocolPath = WriteProtocolToTempFile(testDefinition, logs);
            return new TestExecutionResult(testResult?.Success == true, protocolPath);

            void Runtime_LogMessageCreated(BaseRuntime runtime, string message, FlowBloxLogLevel logLevel)
            {
                logs.Add((DateTime.Now, logLevel, message));
            }
        }

        private static string? WriteProtocolToTempFile(
            FlowBloxTestDefinition testDefinition,
            IEnumerable<(DateTime Timestamp, FlowBloxLogLevel Level, string Message)> logs)
        {
            var snapshot = logs?.ToList() ?? new List<(DateTime Timestamp, FlowBloxLogLevel Level, string Message)>();
            if (snapshot.Count == 0)
                return null;

            var directory = Path.Combine(Path.GetTempPath(), "FlowBlox", "tests");
            Directory.CreateDirectory(directory);

            var safeTestName = IOUtil.GetValidFileName(testDefinition?.Name ?? "test");
            var path = Path.Combine(directory, $"{safeTestName}_{DateTime.Now:yyyyMMdd_HHmmss}.log.txt");

            var builder = new StringBuilder();
            foreach (var entry in snapshot)
            {
                builder.Append('[')
                    .Append(entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"))
                    .Append("] [")
                    .Append(entry.Level)
                    .Append("] ")
                    .AppendLine(entry.Message ?? string.Empty);
            }

            File.WriteAllText(path, builder.ToString());
            return path;
        }

        private void OpenProtocol()
        {
            if (_selectedEntries.Count != 1)
                return;

            var path = _selectedEntries[0].ProtocolPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return;

            _openFile?.Invoke(path);
        }

        private bool CanOpenProtocol()
        {
            if (_selectedEntries.Count != 1 || _openFile == null)
                return false;

            var path = _selectedEntries[0].ProtocolPath;
            return !string.IsNullOrWhiteSpace(path) && File.Exists(path);
        }

        private void ResetStatus()
        {
            var targets = ResolveSelectionOrAll();
            if (targets.Count == 0)
                return;

            foreach (var target in targets)
            {
                DeleteProtocolFile(target);
                target.Status = TestCaseStatus.None;
            }

            UpdateSummary();
            InvalidateCommands();
        }

        private bool CanResetStatus()
            => ResolveSelectionOrAll().Any(x => x.Status != TestCaseStatus.None || !string.IsNullOrWhiteSpace(x.ProtocolPath));

        private void DeleteProtocolFile(TestCaseEntryViewModel entry)
        {
            if (entry == null)
                return;

            var path = entry.ProtocolPath;
            entry.ProtocolPath = null;
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error(
                    $"Failed to delete temporary test file '{path}'.",
                    ex);
            }
        }

        private List<TestCaseEntryViewModel> ResolveSelectionOrAll()
        {
            if (_selectedEntries.Count > 0)
                return _selectedEntries.ToList();

            return TestCases.ToList();
        }

        private void UpdateSummary()
        {
            var successful = TestCases.Count(x => x.Status == TestCaseStatus.Succeeded);
            var failed = TestCases.Count(x => x.Status == TestCaseStatus.Failed);
            var total = TestCases.Count;

            SummaryText = string.Format(TestTexts.Get("StatusSummary_Format"), successful, failed, total);
        }

        private void InvalidateCommands()
        {
            CreateCommand.Invalidate();
            EditCommand.Invalidate();
            DeleteCommand.Invalidate();
            RunCommand.Invalidate();
            OpenProtocolCommand.Invalidate();
            ResetStatusCommand.Invalidate();
        }

        private void Unsubscribe()
        {
            if (_registry != null)
            {
                _registry.OnManagedObjectAdded -= Registry_OnManagedObjectAdded;
                _registry.OnManagedObjectRemoved -= Registry_OnManagedObjectRemoved;
            }

            foreach (var testDefinition in _subscribedTestDefinitions.ToList())
                testDefinition.ComponentChanged -= TestDefinition_ComponentChanged;

            _subscribedTestDefinitions.Clear();
        }

        public void Dispose()
        {
            _disposed = true;
            FlowBloxProjectManager.Instance.ProjectChanged -= ProjectManager_ProjectChanged;
            if (_runtimeStateService != null)
                _runtimeStateService.StateChanged -= RuntimeStateService_StateChanged;

            Unsubscribe();
            _selectedEntries.Clear();
            TestCases.Clear();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private void Dispatch(Action action)
        {
            _dispatch(() =>
            {
                if (!_disposed)
                    action();
            });
        }

        private readonly record struct TestCaseSnapshot(TestCaseStatus Status, string? ProtocolPath);
        private readonly record struct TestExecutionResult(bool Success, string? ProtocolPath);
    }
}
