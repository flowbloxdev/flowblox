using FlowBlox.Core.Constants;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.Resources;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.AvaloniaDesktop.Providers;
using FlowBlox.UICore.Interfaces;
using Avalonia.Input.Platform;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.ViewModels.ProjectPanel;
using System;
using System.Linq;
using System.Threading;


namespace FlowBlox.AppWindow.Contents
{
    public partial class ProjectPanel : NativePanel
    {
        private const int RuntimeFocusUpdateThrottleMilliseconds = 50;

        private readonly ProjectPanelControl _projectPanelControl;
        private readonly IRuntimeStateService _runtimeStateService;
        private readonly RuntimeFocusUpdateThrottler _runtimeFocusUpdateThrottler;
        private FlowBloxRuntime _runtime;
        private Thread _runtimeThread;
        private bool _disposed;

        internal ProjectPanelControl GraphControl => _projectPanelControl;

        public bool IsRuntimeActive => _runtimeStateService?.IsRuntimeActive ?? (_runtime?.Running == true && !_runtime.Aborted);
        public bool IsExternalProjectEditActive => _runtimeStateService?.IsExternalProjectEditActive == true;

        public string RuntimeLogfilePath => ((_runtimeStateService?.CurrentRuntime ?? _runtime) as FlowBloxRuntime)?.GetLogfilePath();

        internal void EnableGridUpdate()
        {
        }

        internal void DisableGridUpdate()
        {
        }

        public ProjectPanel()
        {
            Text = FlowBloxResourceUtil.GetLocalizedString("ProjectPanel_Text", typeof(FlowBloxMainUITexts));
            Name = Text;

            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            _projectPanelControl = new ProjectPanelControl(new ProjectPanelViewModel(
                FlowBloxServiceLocator.Instance.GetService<IProjectPanelDialogs>(),
                text => AppWindow.Instance.Clipboard.SetTextAsync(text),
                Dispatch));
            _projectPanelControl.TransactionMonitorRequested += ProjectPanel_TransactionMonitorRequested;
            _projectPanelControl.IterationHelpRequested += ProjectPanel_IterationHelpRequested;
            _projectPanelControl.UndoRequested += ProjectPanel_UndoRequested;
            _projectPanelControl.RedoRequested += ProjectPanel_RedoRequested;
            _runtimeFocusUpdateThrottler = new RuntimeFocusUpdateThrottler(
                Dispatch,
                _projectPanelControl.MarkRuntimeFocus,
                RuntimeFocusUpdateThrottleMilliseconds);
            _projectPanelControl.ViewModel.ExecuteRuntimeRequested += ProjectPanel_ExecuteRuntimeRequested;
            _projectPanelControl.ViewModel.PauseRuntimeRequested += ProjectPanel_PauseRuntimeRequested;
            _projectPanelControl.ViewModel.StopRuntimeRequested += ProjectPanel_StopRuntimeRequested;

            Content = _projectPanelControl;


        }

        private void OnClosed(EventArgs e) { DisposeProjectPanelResources(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                DisposeProjectPanelResources();

            base.Dispose(disposing);
        }

        private void DisposeProjectPanelResources()
        {
            if (_disposed)
                return;

            _disposed = true;
            _projectPanelControl.ViewModel.ExecuteRuntimeRequested -= ProjectPanel_ExecuteRuntimeRequested;
            _projectPanelControl.ViewModel.PauseRuntimeRequested -= ProjectPanel_PauseRuntimeRequested;
            _projectPanelControl.ViewModel.StopRuntimeRequested -= ProjectPanel_StopRuntimeRequested;
            _projectPanelControl.TransactionMonitorRequested -= ProjectPanel_TransactionMonitorRequested;
            _projectPanelControl.IterationHelpRequested -= ProjectPanel_IterationHelpRequested;
            _projectPanelControl.UndoRequested -= ProjectPanel_UndoRequested;
            _projectPanelControl.RedoRequested -= ProjectPanel_RedoRequested;
            _runtimeFocusUpdateThrottler.Dispose();
        }

        public void UpdateUI(bool gridUpdate = true, bool appWindowUpdate = false)
        {
            if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
            {
                Dispatch(() => UpdateUI(gridUpdate, appWindowUpdate));
                return;
            }

            _projectPanelControl.UpdateRuntimeState(
                IsRuntimeActive,
                _runtime?.Pause == true,
                IsExternalProjectEditActive);
            if (gridUpdate)
                _projectPanelControl.RefreshProject();

            if (appWindowUpdate)
                AppWindow.Instance.UpdateUI();
        }

        internal void AfterProjectFullyInitialized() => _projectPanelControl.RefreshProject();

        internal void OnAfterProjectCreated() => _projectPanelControl.RefreshProject();

        internal void OnAfterProjectOpened(FlowBloxProject project) => _projectPanelControl.RefreshProject();

        internal void OnAfterProjectClosed() => _projectPanelControl.RefreshProject();

        internal void SyncNodeSizesToModel() => _projectPanelControl.SyncNodeSizesToModel();

        internal void PrepareProjectForSave(FlowBloxProject project)
        {
            _projectPanelControl.PrepareNodeLocationForStorage();
        }

        internal void RestoreProjectAfterSaveAttempt(FlowBloxProject project)
        {
            _projectPanelControl.RestoreNodeLocationAfterStorage();
        }

        internal void SaveInnerPanelBitmap(string fileName)
        {
            var visual = _projectPanelControl;
            using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(
                Math.Max(1, (int)Math.Ceiling(visual.Bounds.Width)), Math.Max(1, (int)Math.Ceiling(visual.Bounds.Height))));
            bitmap.Render(visual);
            bitmap.Save(fileName);
        }

        internal void Undo()
        {
            var changelist = FlowBloxServiceLocator.Instance.GetService<FlowBloxProjectComponentProvider>()?.GetCurrentChangelist();
            if (changelist?.CanUndo != true)
                return;

            changelist.Undo();
            UpdateUI(appWindowUpdate: true);
        }

        internal void Redo()
        {
            var changelist = FlowBloxServiceLocator.Instance.GetService<FlowBloxProjectComponentProvider>()?.GetCurrentChangelist();
            if (changelist?.CanRedo != true)
                return;

            changelist.Redo();
            UpdateUI(appWindowUpdate: true);
        }

        private void ProjectPanel_TransactionMonitorRequested(object sender, EventArgs e) =>
            FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Shared.Interfaces.ITransactionMonitorWindowService>()?.Show();

        private void ProjectPanel_UndoRequested(object sender, EventArgs e) => Undo();

        private void ProjectPanel_RedoRequested(object sender, EventArgs e) => Redo();

        private void ProjectPanel_IterationHelpRequested(object sender, EventArgs e) =>
            _ = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance
                .GetService<FlowBlox.UICore.Shared.Interfaces.IComponentGuidanceService>()
                .ShowContentAsync(FlowBlox.UICore.PopUp.Implementations.IterationContextQuickStartContent.CreateContent());

        private void ProjectPanel_ExecuteRuntimeRequested(object sender, EventArgs e)
            => ExecuteRuntime();

        private void ProjectPanel_PauseRuntimeRequested(object sender, EventArgs e)
            => PauseRuntime();

        private void ProjectPanel_StopRuntimeRequested(object sender, EventArgs e)
            => StopRuntime();

        private void StopRuntime()
        {
            if (_runtime == null)
                return;

            _runtime.CancelExecution(
                FlowBlox.Core.Models.Runtime.Debugging.RuntimeCancellationKind.UserCancellation,
                "Runtime execution was cancelled by the user.");
            _runtimeStateService?.AttachRuntime(_runtime);
            UpdateUI();
        }

        private void PauseRuntime()
        {
            if (_runtime == null)
                return;

            _runtime.Pause = true;
            _runtimeStateService?.AttachRuntime(_runtime);
            UpdateUI();
        }

        private void ExecuteRuntime()
        {
            if (FlowBloxProjectManager.Instance.ActiveProject == null)
                return;

            if (IsExternalProjectEditActive)
                return;

            if (IsRuntimeActive && _runtime?.Pause == true)
            {
                _runtime.Pause = false;
                _runtimeStateService?.AttachRuntime(_runtime);
                UpdateUI();
                return;
            }

            try
            {
                var runtime = new FlowBloxRuntime(FlowBloxProjectManager.Instance.ActiveProject);
                _runtimeThread = new Thread(new ThreadStart(runtime.Execute));
                _runtime = runtime;
                _runtime.Running = true;
                _runtimeStateService?.AttachRuntime(runtime);

                runtime.Finish += Runtime_Finish;
                runtime.FocusChanged += Runtime_FocusChanged;
                runtime.PauseContinue += Runtime_PauseContinue;

                AppWindow.Instance.OnBeforeRuntimeStarted(runtime);

                _runtimeThread.Start();
                UpdateUI();
            }
            catch (Exception ex)
            {
                DesktopDialogs.Messages.Show(string.Format(
                        FlowBloxResourceUtil.GetLocalizedString("ProjectPanel_RuntimeStartFailed_Message", typeof(FlowBloxMainUITexts)),
                        ex.Message),
                    FlowBloxResourceUtil.GetLocalizedString("ProjectPanel_RuntimeStartFailed_Title", typeof(FlowBloxMainUITexts)),
                    MessageBoxButtons.Ok,
                    MessageBoxIcon.Information);
            }
        }

        private void Runtime_PauseContinue(bool isPaused) => UpdateUI();

        private void Runtime_FocusChanged(BaseFlowBlock flowBlock)
            => _runtimeFocusUpdateThrottler.Schedule(flowBlock);

        private void Runtime_Finish(object result)
        {
            if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
            {
                Dispatch(() => Runtime_Finish(result));
                return;
            }

            var resetNotificationsOnRuntimeFinish =
                FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.GridResetNotificationsOnRuntimeFinish)?.GetValueBoolean() ?? true;

            if (resetNotificationsOnRuntimeFinish)
                _projectPanelControl.ResetNotifications(_runtime);

            _runtimeFocusUpdateThrottler.ClearPending();
            _projectPanelControl.RefreshProject();

            if (result is Exception exception && exception is not RuntimeCancellationException)
            {
                DesktopDialogs.Messages.Show(string.Format(
                        FlowBloxResourceUtil.GetLocalizedString("ProjectPanel_RuntimeAborted_Message", typeof(FlowBloxMainUITexts)),
                        exception,
                        Environment.NewLine),
                    FlowBloxResourceUtil.GetLocalizedString("ProjectPanel_RuntimeAborted_Title", typeof(FlowBloxMainUITexts)),
                    MessageBoxButtons.Ok,
                    MessageBoxIcon.Error);
            }

            _runtime = null;
            AppWindow.Instance.OnAfterRuntimeFinished();
            UpdateUI();
        }
    }
}
