using FlowBlox.Core.Extensions;
using FlowBlox.Core.Constants;
using FlowBlox.AIAssistant.History;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.Core.Logging;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Utilities;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace FlowBlox.UICore.ViewModels
{
    public class AiAssistantChatViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly AiAssistantService _service;
        private readonly DefaultToolApi _toolApi;
        public AssistantComponentContext? ComponentContext => _service.ComponentContext;
        public bool IsComponentMode => ComponentContext != null;
        private readonly IAssistantDesktopServices _desktop;
        private bool _disposed;
        private readonly IFlowBloxMessageBoxService _messageBoxService;
        private readonly IRuntimeStateService _runtimeStateService;
        private readonly Action<Action> _dispatch;
        private CancellationTokenSource? _cts;
        private AssistantRunControl? _runControl;
        private string _currentInput = string.Empty;
        private bool _isBusy;
        private bool _isRuntimeActive;
        private bool _isExternalProjectEditActive;
        private Func<AIAssistantProjectStateSnapshot?>? _captureProjectState;
        private Func<AIAssistantProjectStateSnapshot, Task<bool>>? _restoreProjectState;
        private Action? _beforeAutomaticLayoutAdjustment;
        private AIAssistantProjectStateSnapshot? _stateBeforeLastPrompt;
        private AIAssistantProjectStateSnapshot? _stateAfterLastPrompt;
        private bool _isPromptStateUndone;
        private readonly AiAssistantHistoryStore _historyStore = AiAssistantHistoryStore.Instance;
        private AiAssistantHistoryDocument? _currentHistory;
        private string? _currentHistoryFilePath;
        private bool _canGoBackToHistory;
        private string _communicationStatusText = string.Empty;
        private bool _wasPaused;

        public ObservableCollection<AssistantTranscriptLine> Transcript { get; } = new ObservableCollection<AssistantTranscriptLine>();
        public RelayCommand NewHistoryCommand { get; }
        public RelayCommand BackToHistoryCommand { get; }
        public RelayCommand SubmitCommand { get; }
        public RelayCommand DemoPromptsCommand { get; }
        public RelayCommand ContinueCommand { get; }
        public RelayCommand StopCommand { get; }
        public RelayCommand PauseCommand { get; }
        public bool IsPauseRequested => _runControl?.IsPauseRequested == true;
        public bool IsPaused => _runControl?.IsPaused == true;
        public string PauseButtonText => FlowBloxResourceUtil.GetLocalizedString(
            IsPauseRequested && !IsPaused ? "Button_PausePending" : "Button_Pause", typeof(AssistantChatTexts));
        public RelayCommand CopyTranscriptEntryCommand { get; }
        public RelayCommand OpenTranscriptEntryInEditorCommand { get; }
        public RelayCommand OpenCommunicationProtocolDirectoryCommand { get; }
        public RelayCommand OpenDebugToolsCommand { get; }
        public RelayCommand UndoProjectStateCommand { get; }
        public RelayCommand RedoProjectStateCommand { get; }
        public RelayCommand ResetSessionUsageCommand { get; }

        public string CurrentInput
        {
            get => _currentInput;
            set
            {
                if (_currentInput != value)
                {
                    _currentInput = value;
                    OnPropertyChanged(nameof(CurrentInput));
                    OnPropertyChanged(nameof(IsInputEmpty));
                    SubmitCommand.Invalidate();
                }
            }
        }

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (_isBusy != value)
                {
                    _isBusy = value;
                    OnPropertyChanged(nameof(IsBusy));
                    OnPropertyChanged(nameof(CanEditInput));
                    OnPropertyChanged(nameof(InputWatermark));
                    SubmitCommand.Invalidate();
                    StopCommand.Invalidate();
                    ContinueCommand.Invalidate();
                    PauseCommand.Invalidate();
                    NewHistoryCommand.Invalidate();
                    BackToHistoryCommand.Invalidate();
                    RefreshUndoRedoState();
                }
            }
        }

        public bool CanEditInput => true;
        public bool IsInputEmpty => string.IsNullOrEmpty(CurrentInput);
        public string InputWatermark => FlowBloxResourceUtil.GetLocalizedString(
            IsBusy ? "Watermark_FollowUpPrompt" : IsComponentMode ? "Watermark_ComponentPrompt" : "Watermark_InitialPrompt",
            typeof(AssistantChatTexts));
        public string ContinueButtonText => FlowBloxResourceUtil.GetLocalizedString(
            "Button_Continue", typeof(AssistantChatTexts));
        public string ContinueTooltip => FlowBloxResourceUtil.GetLocalizedString(
            "Tooltip_Continue", typeof(AssistantChatTexts));
        public string SubmitButtonText => FlowBloxResourceUtil.GetLocalizedString(
            "Button_Submit", typeof(AssistantChatTexts));
        public string CurrentConversationSummary => _service.CurrentConversationSummary;
        public bool HasConversationSummary => !string.IsNullOrWhiteSpace(CurrentConversationSummary);

        public bool CanGoBackToHistory
        {
            get => !IsBusy && _canGoBackToHistory;
            set
            {
                if (_canGoBackToHistory == value)
                    return;

                _canGoBackToHistory = value;
                OnPropertyChanged(nameof(CanGoBackToHistory));
                BackToHistoryCommand.Invalidate();
            }
        }

        public bool ShowProviderConfigurationWarning => !_isProviderConfigured;
        public bool ShowIntroHeader => IsComponentMode || Transcript.Count == 0;
        public string HeaderDescription => IsComponentMode
            ? string.Format(CultureInfo.CurrentCulture,
                FlowBloxResourceUtil.GetLocalizedString("Header_ComponentDescription", typeof(AssistantChatTexts)),
                ComponentContext.Target.Name)
            : FlowBloxResourceUtil.GetLocalizedString("Header_Description", typeof(AssistantChatTexts));
        public bool HasSessionUsage => _service.SessionUsage.Requests > 0;
        public string CommunicationStatusText
        {
            get => _communicationStatusText;
            private set
            {
                var normalizedValue = value ?? string.Empty;
                if (string.Equals(_communicationStatusText, normalizedValue, StringComparison.Ordinal))
                    return;

                _communicationStatusText = normalizedValue;
                OnPropertyChanged(nameof(CommunicationStatusText));
                OnPropertyChanged(nameof(HasCommunicationStatus));
            }
        }

        public bool HasCommunicationStatus => !string.IsNullOrWhiteSpace(CommunicationStatusText);

        public string EstimatedCostText => string.Format(
            CultureInfo.CurrentCulture,
            FlowBloxResourceUtil.GetLocalizedString("TokenMonitor_Format", typeof(AssistantChatTexts)),
            _service.SessionUsage.UnpricedRequests > 0
                ? FlowBloxResourceUtil.GetLocalizedString("Cost_Unavailable", typeof(AssistantChatTexts))
                : "$" + _service.SessionUsage.EstimatedCost.ToString("0.00", CultureInfo.InvariantCulture));

        public string CacheSavingsText
        {
            get
            {
                var usage = _service.SessionUsage;
                if (usage.UnpricedRequests > 0 || usage.IncompleteUsageRequests > 0)
                {
                    return string.Format(
                        CultureInfo.CurrentCulture,
                        FlowBloxResourceUtil.GetLocalizedString("CacheSavings_Format", typeof(AssistantChatTexts)),
                        FlowBloxResourceUtil.GetLocalizedString("Cost_Unavailable", typeof(AssistantChatTexts)));
                }

                var savedAmount = "$" + usage.SavedByCaching.ToString("0.00", CultureInfo.InvariantCulture);
                return usage.CostSavingRate.HasValue
                    ? string.Format(
                        CultureInfo.CurrentCulture,
                        FlowBloxResourceUtil.GetLocalizedString("CacheSavings_WithRate_Format", typeof(AssistantChatTexts)),
                        savedAmount,
                        usage.CostSavingRate.Value.ToString("P1", CultureInfo.CurrentCulture))
                    : string.Format(
                        CultureInfo.CurrentCulture,
                        FlowBloxResourceUtil.GetLocalizedString("CacheSavings_Format", typeof(AssistantChatTexts)),
                        savedAmount);
            }
        }

        public bool CanUndoProjectState =>
            !IsBusy &&
            _stateBeforeLastPrompt != null &&
            _stateAfterLastPrompt != null &&
            !_isPromptStateUndone;

        public bool CanRedoProjectState =>
            !IsBusy &&
            _stateBeforeLastPrompt != null &&
            _stateAfterLastPrompt != null &&
            _isPromptStateUndone;

        public event EventHandler? NewHistoryRequested;
        public event EventHandler? HistoryRequested;
        public event EventHandler? DebugToolsRequested;
        public event EventHandler? BeforeAutomaticLayoutAdjustment;
        private bool _isProviderConfigured;

        public AiAssistantChatViewModel(Action<Action>? dispatch = null)
        {
            _dispatch = dispatch ?? UiDispatch.Capture();
            _desktop = FlowBloxServiceLocator.Instance.GetService<IAssistantDesktopServices>();
            _messageBoxService = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>();
            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            var toolApi = new DefaultToolApi
            {
                ToolExecutionConfirmationAsyncCallback = ConfirmToolExecutionRequestAsync
            };
            _toolApi = toolApi;
            _service = new AiAssistantService(
                new AiProviderExecutor(),
                toolApi,
                FlowBloxLogManager.Instance.GetLogger());
            _service.TranscriptLineAdded += Service_TranscriptLineAdded;
            _service.SessionUsageChanged += Service_SessionUsageChanged;
            _service.CommunicationStatusChanged += Service_CommunicationStatusChanged;
            _service.ConversationSummaryChanged += Service_ConversationSummaryChanged;
            _service.BeforeAutomaticLayoutAdjustment += Service_BeforeAutomaticLayoutAdjustment;

            NewHistoryCommand = new RelayCommand(() => NewHistoryRequested?.Invoke(this, EventArgs.Empty), () => !IsBusy);
            BackToHistoryCommand = new RelayCommand(RequestHistoryOverview, () => CanGoBackToHistory);
            SubmitCommand = new RelayCommand(async () => await SubmitAsync(), CanSubmit);
            DemoPromptsCommand = new RelayCommand(OpenDemoPrompts);
            ContinueCommand = new RelayCommand(Continue, CanContinue);
            StopCommand = new RelayCommand(Stop, () => IsBusy);
            PauseCommand = new RelayCommand(Pause, () => IsBusy && !IsPauseRequested);
            CopyTranscriptEntryCommand = new RelayCommand(CopyTranscriptEntry);
            OpenTranscriptEntryInEditorCommand = new RelayCommand(OpenTranscriptEntryInEditor);
            OpenCommunicationProtocolDirectoryCommand = new RelayCommand(OpenCommunicationProtocolDirectory);
            OpenDebugToolsCommand = new RelayCommand(
                () => DebugToolsRequested?.Invoke(this, EventArgs.Empty));
            UndoProjectStateCommand = new RelayCommand(async () => await UndoProjectStateAsync(), () => CanUndoProjectState);
            RedoProjectStateCommand = new RelayCommand(async () => await RedoProjectStateAsync(), () => CanRedoProjectState);
            ResetSessionUsageCommand = new RelayCommand(ResetSessionUsage, () => HasSessionUsage);

            if (_runtimeStateService != null)
            {
                _runtimeStateService.StateChanged += RuntimeStateService_StateChanged;
                _isRuntimeActive = _runtimeStateService.IsRuntimeActive;
                _isExternalProjectEditActive = _runtimeStateService.IsExternalProjectEditActive;
            }

            RefreshProviderConfigurationState();
        }

        public void ConfigureComponentContext(AssistantComponentContext context)
        {
            _service.ComponentContext = context;
            _toolApi.ComponentContext = context;
            OnPropertyChanged(nameof(IsComponentMode));
            OnPropertyChanged(nameof(HeaderDescription));
            OnPropertyChanged(nameof(ShowIntroHeader));
            OnPropertyChanged(nameof(InputWatermark));
        }

        private async void OpenDemoPrompts()
        {
            var nativeDialogs = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance
                .GetService<FlowBlox.UICore.Shared.Interfaces.IDemoPromptsDialogService>();
            var selectedPrompt = nativeDialogs == null ? null : await nativeDialogs.ShowDemoPromptsAsync();
            if (string.IsNullOrWhiteSpace(selectedPrompt))
            {
                return;
            }

            CurrentInput = selectedPrompt;
        }

        private bool CanSubmit()
        {
            if (string.IsNullOrWhiteSpace(CurrentInput) || _isRuntimeActive)
                return false;

            return IsBusy
                ? _runControl != null
                : !_isExternalProjectEditActive;
        }

        private bool CanContinue()
        {
            return IsBusy && IsPaused;
        }

        private void Service_BeforeAutomaticLayoutAdjustment(object? sender, EventArgs e)
        {
            _beforeAutomaticLayoutAdjustment?.Invoke();
            BeforeAutomaticLayoutAdjustment?.Invoke(this, EventArgs.Empty);
        }

        private async Task SubmitAsync()
        {
            if (!CanSubmit())
                return;

            if (!IsBusy)
            {
                RefreshProviderConfigurationState();
                if (ShowProviderConfigurationWarning)
                {
                    await _messageBoxService.ShowMessageBoxAsync(
                        FlowBloxResourceUtil.GetLocalizedString("Warning_MissingProvider", typeof(AssistantChatTexts)),
                        FlowBloxResourceUtil.GetLocalizedString("Message_ProviderConfiguration_Title", typeof(AssistantChatTexts)),
                        FlowBloxMessageBoxTypes.Warning);
                    return;
                }
            }

            var input = CurrentInput.Trim();
            CurrentInput = string.Empty;

            EnsureCurrentHistory();
            if (IsBusy)
            {
                if (_runControl?.TryStageUserMessage(input) == true)
                {
                    AddUserTranscriptLine(input);
                    SaveCurrentHistory();
                }
                else
                {
                    CurrentInput = input;
                }
                return;
            }

            var stateBeforePrompt = _captureProjectState?.Invoke();
            var promptCompleted = false;
            AddUserTranscriptLine(input);

            var externalProjectEditActivated = false;

            try
            {
                _runControl = new AssistantRunControl();
                _runControl.StateChanged += RunControl_StateChanged;
                _wasPaused = false;
                NotifyPauseStateChanged();
                IsBusy = true;
                externalProjectEditActivated = true;
                _runtimeStateService?.SetExternalProjectEditActive(true);
                _cts = new CancellationTokenSource();

                await _service.ExecutePromptAsync(input, _cts.Token, _runControl);
                promptCompleted = true;
            }
            catch (OperationCanceledException)
            {
                AddTranscriptLine(new AssistantTranscriptLine
                {
                    Kind = AssistantTranscriptKind.Status,
                    Text = FlowBloxResourceUtil.GetLocalizedString("Status_Stopped", typeof(AssistantChatTexts)),
                    Timestamp = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                AddTranscriptLine(new AssistantTranscriptLine
                {
                    Kind = AssistantTranscriptKind.Error,
                    Text = ex.Message,
                    Timestamp = DateTime.Now
                });
            }
            finally
            {
                if (_runControl != null)
                    _runControl.StateChanged -= RunControl_StateChanged;
                _runControl = null;
                _wasPaused = false;
                NotifyPauseStateChanged();
                IsBusy = false;
                if (externalProjectEditActivated)
                    _runtimeStateService?.SetExternalProjectEditActive(false);

                _cts?.Dispose();
                _cts = null;
                ClearCommunicationStatus();

                SaveCurrentHistory();
                CapturePromptUndoRedoState(promptCompleted, stateBeforePrompt);
            }
        }

        private void CapturePromptUndoRedoState(
            bool promptCompleted,
            AIAssistantProjectStateSnapshot? stateBeforePrompt)
        {
            if (IsComponentMode || !promptCompleted || stateBeforePrompt == null)
                return;

            var stateAfterPrompt = _captureProjectState?.Invoke();
            if (stateAfterPrompt == null)
                return;

            _stateBeforeLastPrompt = stateBeforePrompt;
            _stateAfterLastPrompt = stateAfterPrompt;
            _isPromptStateUndone = false;
            RefreshUndoRedoState();
        }

        private void RuntimeStateService_StateChanged(object? sender, Events.RuntimeStateChangedEventArgs e)
        {
            Dispatch(() =>
            {
                if (_isRuntimeActive == e.IsRuntimeActive &&
                    _isExternalProjectEditActive == e.IsExternalProjectEditActive)
                    return;

                _isRuntimeActive = e.IsRuntimeActive;
                _isExternalProjectEditActive = e.IsExternalProjectEditActive;
                SubmitCommand.Invalidate();
                ContinueCommand.Invalidate();
            });
        }

        private void Pause()
        {
            if (!IsBusy || _runControl == null || IsPauseRequested)
                return;

            _runControl.RequestPause();
            NotifyPauseStateChanged();
        }

        private void Continue()
        {
            if (!CanContinue())
                return;

            _runControl?.Continue();
        }

        private void RunControl_StateChanged(object? sender, EventArgs e)
        {
            Dispatch(() =>
            {
                var isPaused = IsPaused;
                if (isPaused && !_wasPaused)
                {
                    AddTranscriptLine(new AssistantTranscriptLine
                    {
                        Kind = AssistantTranscriptKind.Status,
                        Text = FlowBloxResourceUtil.GetLocalizedString("Status_Paused", typeof(AssistantChatTexts)),
                        Timestamp = DateTime.Now
                    });
                    SaveCurrentHistory();
                }

                _wasPaused = isPaused;
                NotifyPauseStateChanged();
            });
        }

        private void NotifyPauseStateChanged()
        {
            OnPropertyChanged(nameof(IsPauseRequested));
            OnPropertyChanged(nameof(IsPaused));
            OnPropertyChanged(nameof(PauseButtonText));
            PauseCommand.Invalidate();
            ContinueCommand.Invalidate();
            StopCommand.Invalidate();
        }

        private void Stop()
        {
            if (!IsBusy)
                return;

            _cts?.Cancel();
        }

        private void AddUserTranscriptLine(string input)
        {
            AddTranscriptLine(new AssistantTranscriptLine
            {
                Kind = AssistantTranscriptKind.User,
                Text = input,
                Timestamp = DateTime.Now
            });
        }

        private async void RequestHistoryOverview()
        {
            if (HasUnsavedFirstMessageDraft() && !await ConfirmDiscardFirstMessageDraftAsync())
                return;

            HistoryRequested?.Invoke(this, EventArgs.Empty);
        }

        private bool HasUnsavedFirstMessageDraft()
        {
            return Transcript.Count == 0 && !string.IsNullOrWhiteSpace(CurrentInput);
        }

        private async Task<bool> ConfirmDiscardFirstMessageDraftAsync()
        {
            var decision = await _messageBoxService.ShowMessageBoxAsync(
                FlowBloxResourceUtil.GetLocalizedString("Message_DiscardUnsentDraft_Description", typeof(AssistantChatTexts)),
                FlowBloxResourceUtil.GetLocalizedString("Message_DiscardUnsentDraft_Title", typeof(AssistantChatTexts)),
                FlowBloxMessageBoxTypes.Question);

            return decision == FlowBloxMessageBoxDialogResult.Yes;
        }

        private async Task UndoProjectStateAsync()
        {
            if (!CanUndoProjectState || _restoreProjectState == null || _stateBeforeLastPrompt == null)
                return;

            if (await _restoreProjectState.Invoke(_stateBeforeLastPrompt))
            {
                _isPromptStateUndone = true;
                RefreshUndoRedoState();
            }
        }

        private async Task RedoProjectStateAsync()
        {
            if (!CanRedoProjectState || _restoreProjectState == null || _stateAfterLastPrompt == null)
                return;

            if (await _restoreProjectState.Invoke(_stateAfterLastPrompt))
            {
                _isPromptStateUndone = false;
                RefreshUndoRedoState();
            }
        }

        private void Service_TranscriptLineAdded(object? sender, AssistantTranscriptLine line)
        {
            AddTranscriptLine(line);
        }

        private void Dispatch(Action action)
        {
            if (_disposed)
                return;

            _dispatch(() =>
            {
                if (!_disposed)
                    action();
            });
        }

        private void Service_SessionUsageChanged(object? sender, EventArgs args) => Dispatch(NotifySessionUsageChanged);

        private void NotifySessionUsageChanged()
        {
            OnPropertyChanged(nameof(HasSessionUsage));
            OnPropertyChanged(nameof(EstimatedCostText));
            OnPropertyChanged(nameof(CacheSavingsText));
            ResetSessionUsageCommand?.Invalidate();
        }

        private void Service_CommunicationStatusChanged(object? sender, AssistantCommunicationStatusChangedEventArgs e) =>
            Dispatch(() => CommunicationStatusText = e?.IsVisible == true ? e.Text : string.Empty);

        public AiAssistantService DiagnosticService => _service;

        private void Service_ConversationSummaryChanged(object? sender, EventArgs e) => Dispatch(NotifySummaryChanged);

        private void NotifySummaryChanged()
        {
            OnPropertyChanged(nameof(CurrentConversationSummary));
            OnPropertyChanged(nameof(HasConversationSummary));
        }

        private void ResetSessionUsage()
        {
            _service.ResetSessionUsage();
            SaveCurrentHistory();
        }

        private async Task<bool> ConfirmToolExecutionRequestAsync(ToolRequest request)
        {
            if (request == null)
                return true;

            if (string.Equals(request.ToolName, "ExecuteInputFileCommand", StringComparison.OrdinalIgnoreCase) &&
                !await ConfirmInputFileCommandExecutionAsync(request))
                return false;

            if (string.Equals(request.ToolName, "RunProjectDebugTest", StringComparison.OrdinalIgnoreCase) &&
                !await ConfirmExternalProjectDebugExecutionAsync(request))
                return false;

            if (string.Equals(request.ToolName, "ExecuteExternalProject", StringComparison.OrdinalIgnoreCase) &&
                !await ConfirmProjectExecutionAsync(request))
                return false;

            return true;
        }

        private async Task<bool> ConfirmExternalProjectDebugExecutionAsync(ToolRequest request)
        {
            var projectFile = FlowBloxFieldHelper.ReplaceFieldsInString(
                request.Arguments?.Value<string>("projectFile") ??
                request.Arguments?.Value<string>("confirmationProjectFile") ??
                string.Empty);

            var reason = (request.Arguments?.Value<string>("reason") ?? string.Empty).Trim();
            return string.IsNullOrWhiteSpace(reason) ||
                   await _desktop.ConfirmProjectExecutionAsync(projectFile, reason, request);
        }

        private async Task<bool> ConfirmProjectExecutionAsync(ToolRequest request)
        {
            var reason = (request.Arguments?.Value<string>("reason") ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(reason))
                return true;

            var projectFile = FlowBloxFieldHelper.ReplaceFieldsInString(
                request.Arguments?.Value<string>("projectFile") ??
                request.Arguments?.Value<string>("confirmationProjectFile") ?? string.Empty);
            return await _desktop.ConfirmProjectExecutionAsync(projectFile, reason, request);
        }

        private async Task<bool> ConfirmInputFileCommandExecutionAsync(ToolRequest request)
        {
            var key = request.Arguments?.Value<string>("key") ?? string.Empty;
            var message = string.Format(
                FlowBloxResourceUtil.GetLocalizedString("Message_ExecuteInputFileCommand_Confirm_Description", typeof(AssistantChatTexts)),
                key);

            var title = FlowBloxResourceUtil.GetLocalizedString("Message_ExecuteInputFileCommand_Confirm_Title", typeof(AssistantChatTexts));
            var decision = await _messageBoxService.ShowMessageBoxAsync(message, title, FlowBloxMessageBoxTypes.Question);

            return decision == FlowBloxMessageBoxDialogResult.Yes;
        }

        private async void CopyTranscriptEntry(object parameter)
        {
            if (parameter is not AssistantTranscriptLine line)
                return;

            var content = GetTranscriptContent(line);
            if (string.IsNullOrWhiteSpace(content))
                return;

            await _desktop.CopyTextAsync(content);
        }

        private void OpenTranscriptEntryInEditor(object parameter)
        {
            if (parameter is not AssistantTranscriptLine line)
                return;

            var content = GetTranscriptContent(line);
            if (string.IsNullOrWhiteSpace(content))
                return;

            var subject = $"AIAssistant_{line.Timestamp:yyyyMMdd_HHmmss}_{line.Kind}";
            _desktop.OpenInEditor(content, subject);
        }

        private async void OpenCommunicationProtocolDirectory(object _)
        {
            try
            {
                var options = FlowBloxOptions.GetOptionInstance();
                var directory = options.GetOption(OptionsConstants.AICommuncationProtocolDir)?.Value;
                if (string.IsNullOrWhiteSpace(directory))
                {
                    directory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "FlowBlox",
                        "logs",
                        "ai_assistant_protocol");
                }

                if (!Directory.Exists(directory))
                {
                    await _messageBoxService.ShowMessageBoxAsync(
                        string.Format(
                            FlowBloxResourceUtil.GetLocalizedString("Message_CommunicationProtocolDirectory_NotFound_Description", typeof(AssistantChatTexts)),
                            directory),
                        FlowBloxResourceUtil.GetLocalizedString("Message_CommunicationProtocolDirectory_NotFound_Title", typeof(AssistantChatTexts)),
                        FlowBloxMessageBoxTypes.Warning);
                    return;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = directory,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                await _messageBoxService.ShowMessageBoxAsync(
                    string.Format(
                        FlowBloxResourceUtil.GetLocalizedString("Message_CommunicationProtocolDirectory_OpenFailed_Description", typeof(AssistantChatTexts)),
                        ex.Message),
                    FlowBloxResourceUtil.GetLocalizedString("Message_CommunicationProtocolDirectory_OpenFailed_Title", typeof(AssistantChatTexts)),
                    FlowBloxMessageBoxTypes.Error);
            }
        }

        public void StartNewHistory()
        {
            if (IsBusy)
                return;

            var snapshot = _captureProjectState?.Invoke();
            _service.ResetSession();
            Transcript.Clear();
            NotifyTranscriptStateChanged();
            ClearCommunicationStatus();
            _currentHistory = new AiAssistantHistoryDocument
            {
                HistoryGuid = Guid.NewGuid(),
                ProjectGuid = snapshot?.ProjectGuid ?? Guid.Empty,
                ComponentScope = snapshot?.ComponentScope ?? string.Empty,
                CreatedAt = DateTimeOffset.Now,
                UpdatedAt = DateTimeOffset.Now
            };
            _currentHistoryFilePath = null;
            CurrentInput = string.Empty;
            RefreshNavigationState();
        }

        public void OpenHistory(AiAssistantHistoryListItem item)
        {
            if (IsBusy || item == null)
                return;

            var history = _historyStore.Load(item.FilePath);
            if (history == null || !string.Equals(history.ComponentScope,
                _captureProjectState?.Invoke()?.ComponentScope ?? string.Empty, StringComparison.Ordinal))
                return;

            _currentHistory = history;
            _currentHistoryFilePath = item.FilePath;
            Transcript.Clear();
            foreach (var line in history.Transcripts ?? new List<AssistantTranscriptLine>())
                Transcript.Add(line);

            _service.RestoreSession(history);
            NotifySessionUsageChanged();
            ClearCommunicationStatus();
            NotifyTranscriptStateChanged();
            CurrentInput = string.Empty;
        }

        private void EnsureCurrentHistory()
        {
            if (_currentHistory != null)
                return;

            var snapshot = _captureProjectState?.Invoke();
            _currentHistory = new AiAssistantHistoryDocument
            {
                HistoryGuid = Guid.NewGuid(),
                ProjectGuid = snapshot?.ProjectGuid ?? Guid.Empty,
                ComponentScope = snapshot?.ComponentScope ?? string.Empty,
                CreatedAt = DateTimeOffset.Now,
                UpdatedAt = DateTimeOffset.Now
            };
        }

        private void SaveCurrentHistory()
        {
            if (_currentHistory == null || Transcript.Count == 0)
                return;

            _service.UpdateHistorySessionMetadata(_currentHistory);
            _currentHistory.Transcripts = Transcript.ToList();
            _currentHistoryFilePath = _historyStore.CreateOrUpdateHistory(_currentHistory, _currentHistoryFilePath);
            RefreshNavigationState();
        }

        private void RefreshHistories()
        {
            var projectGuid = _captureProjectState?.Invoke()?.ProjectGuid;
            _historyStore.Initialize(projectGuid);
            _historyStore.Refresh(projectGuid);
            RefreshNavigationState();
        }

        private void RefreshNavigationState()
        {
            OnPropertyChanged(nameof(CanGoBackToHistory));
            BackToHistoryCommand.Invalidate();
            NewHistoryCommand.Invalidate();
        }
        private static string GetTranscriptContent(AssistantTranscriptLine line)
        {
            if (line == null)
                return string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine($"Timestamp: {line.Timestamp:O}");
            sb.AppendLine($"Kind: {line.Kind}");

            if (!string.IsNullOrWhiteSpace(line.Text))
            {
                sb.AppendLine();
                sb.AppendLine("Text:");
                sb.AppendLine(line.Text);
            }

            if (!string.IsNullOrWhiteSpace(line.InternalContent))
            {
                sb.AppendLine();
                sb.AppendLine("Details:");
                sb.AppendLine(line.InternalContent);
            }

            return sb.ToString().TrimEnd();
        }

        private void AddTranscriptLine(AssistantTranscriptLine line)
        {
            if (line == null)
                return;

            Dispatch(() =>
            {
                Transcript.Add(line);
                NotifyTranscriptStateChanged();
            });
        }

        public void ResetForProjectInitialization()
        {
            Stop();
            _service.ResetSession();
            Transcript.Clear();
            NotifyTranscriptStateChanged();
            ClearCommunicationStatus();
            _currentHistory = null;
            _currentHistoryFilePath = null;
            RefreshHistories();
            CurrentInput = string.Empty;
            IsBusy = false;
            _runtimeStateService?.SetExternalProjectEditActive(false);
            _stateBeforeLastPrompt = null;
            _stateAfterLastPrompt = null;
            _isPromptStateUndone = false;
            RefreshProviderConfigurationState();
            RefreshHistories();
            RefreshUndoRedoState();
        }

        private void NotifyTranscriptStateChanged()
        {
            OnPropertyChanged(nameof(ShowIntroHeader));
        }

        private void ClearCommunicationStatus()
        {
            CommunicationStatusText = string.Empty;
        }

        public void ConfigureProjectStateAccess(
            Func<AIAssistantProjectStateSnapshot?> captureProjectState,
            Func<AIAssistantProjectStateSnapshot, Task<bool>> restoreProjectState)
        {
            _captureProjectState = captureProjectState;
            _restoreProjectState = restoreProjectState;
            RefreshHistories();
            var snapshot = _captureProjectState?.Invoke();
            if (_currentHistory != null && _currentHistory.ProjectGuid == Guid.Empty && Transcript.Count == 0)
                _currentHistory.ProjectGuid = snapshot?.ProjectGuid ?? Guid.Empty;

            RefreshUndoRedoState();
        }

        public void ConfigureBeforeAutomaticLayoutAdjustment(Action beforeAutomaticLayoutAdjustment)
        {
            _beforeAutomaticLayoutAdjustment = beforeAutomaticLayoutAdjustment;
        }

        public AssistantConfiguration GetConfiguration(out string error) => _service.GetConfiguration(out error);

        public bool SaveConfiguration(AssistantConfiguration configuration, out string error) =>
            SaveConfigurationInternal(configuration, out error);

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private void RefreshUndoRedoState()
        {
            OnPropertyChanged(nameof(CanUndoProjectState));
            OnPropertyChanged(nameof(CanRedoProjectState));
            UndoProjectStateCommand.Invalidate();
            RedoProjectStateCommand.Invalidate();
        }

        public void RefreshProviderConfigurationState()
        {
            var configuration = _service.GetConfiguration(out _);
            var provider = configuration?.SelectedProvider;
            var isConfigured = provider != null &&
                !string.IsNullOrWhiteSpace(provider.Resolve(owner => owner.ApiKey));

            if (_isProviderConfigured == isConfigured)
                return;

            _isProviderConfigured = isConfigured;
            OnPropertyChanged(nameof(ShowProviderConfigurationWarning));
        }

        private bool SaveConfigurationInternal(AssistantConfiguration configuration, out string error)
        {
            var success = _service.SaveConfiguration(configuration, out error);
            if (success)
                RefreshProviderConfigurationState();
            RefreshHistories();

            return success;
        }

        public void Dispose()
        {
            _disposed = true;
            _cts?.Cancel();
            if (_runtimeStateService != null)
                _runtimeStateService.StateChanged -= RuntimeStateService_StateChanged;

            _service.TranscriptLineAdded -= Service_TranscriptLineAdded;
            _service.SessionUsageChanged -= Service_SessionUsageChanged;
            _service.CommunicationStatusChanged -= Service_CommunicationStatusChanged;
            _service.ConversationSummaryChanged -= Service_ConversationSummaryChanged;
            _service.BeforeAutomaticLayoutAdjustment -= Service_BeforeAutomaticLayoutAdjustment;
        }
    }
}
