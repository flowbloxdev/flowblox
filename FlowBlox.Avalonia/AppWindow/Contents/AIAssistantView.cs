using FlowBlox.AvaloniaDesktop.Services;
#nullable enable annotations
using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Json;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;
using Newtonsoft.Json;
using System;
using System.Threading.Tasks;

using NativeAssistantControl = FlowBlox.UICore.Avalonia.Views.AIAssistantControl;
using NativeDebugView = FlowBlox.UICore.Avalonia.Views.AiAssistantDebugView;

namespace FlowBlox.AppWindow.Contents
{
    public class AIAssistantView : NativePanel
    {
        private readonly NativeAssistantControl _assistantControl;
        private readonly AIAssistantViewModel _viewModel;
        private NativeDebugView _debugWindow;
        private bool _quickStartScheduled;

        public AIAssistantView()
        {
            Text = "AI Assistant";
            Name = nameof(AIAssistantView);

            FlowBloxServiceLocator.Instance.RegisterServicesFromCurrentAppDomain();
            FlowBloxOptions.GetOptionInstance().InitDefaults(false);
            _viewModel = new AIAssistantViewModel(Dispatch);
            _assistantControl = new NativeAssistantControl(_viewModel);
            Content = _assistantControl;


            _assistantControl.ConfigurationRequested += AssistantControl_ConfigurationRequested;
            _assistantControl.QuickStartRequested += AssistantControl_QuickStartRequested;
            _assistantControl.AttachedToVisualTree += AssistantControl_Attached;
            _viewModel.PropertyChanged += AssistantViewModel_PropertyChanged;

            if (_viewModel != null)
            {
                _viewModel.ConfigureProjectStateAccess(CaptureCurrentProjectState, RestoreProjectStateAsync);
                _viewModel.ChatViewModel.DebugToolsRequested += ChatViewModel_DebugToolsRequested;
            }
        }

        internal void AfterProjectFullyInitialized()
        {
            _viewModel?.ResetForProjectInitialization();
        }

        internal void ConfigureBeforeAutomaticLayoutAdjustment(Action beforeAutomaticLayoutAdjustment)
        {
            _viewModel?.ConfigureBeforeAutomaticLayoutAdjustment(beforeAutomaticLayoutAdjustment);
        }

        internal void ShowDebugTools()
        {
            if (_viewModel == null)
                return;

            if (_debugWindow != null)
            {
                _debugWindow.Activate();
                return;
            }

            _debugWindow = new NativeDebugView(_viewModel.ChatViewModel);
            _debugWindow.Closed += (_, _) => _debugWindow = null;
            var owner = AppWindow.Instance;
            _debugWindow.Icon = owner?.Icon;
            if (owner != null)
                _debugWindow.Show(owner);
            else
                _debugWindow.Show();
        }

        private void ChatViewModel_DebugToolsRequested(object sender, EventArgs e) => ShowDebugTools();

        private AIAssistantProjectStateSnapshot? CaptureCurrentProjectState()
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            if (project == null)
                return null;

            project.RefreshOrderedTopLevelCollectionsForSerialization();

            return new AIAssistantProjectStateSnapshot
            {
                ProjectGuid = project.ProjectGuid,
                ProjectName = project.ProjectName ?? string.Empty,
                ProjectFilePath = project.ProjectFilePath,
                ProjectJson = JsonConvert.SerializeObject(project, JsonSettings.ProjectExport()),
                ExtensionsJson = JsonConvert.SerializeObject(project.Extensions ?? new()),
                ProjectSpaceGuid = project.ProjectSpaceGuid ?? string.Empty,
                ProjectSpaceVersion = project.ProjectSpaceVersion,
                ProjectSpaceEndpointUri = project.ProjectSpaceEndpointUri ?? string.Empty
            };
        }

        private async Task<bool> RestoreProjectStateAsync(AIAssistantProjectStateSnapshot snapshot)
        {
            if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.ProjectJson))
                return false;

            try
            {
                var restoredProject = FlowBloxProject.FromJsonContents(
                    snapshot.ProjectJson,
                    snapshot.ExtensionsJson,
                    string.IsNullOrWhiteSpace(snapshot.ProjectSpaceGuid) ? null : snapshot.ProjectSpaceGuid,
                    snapshot.ProjectSpaceVersion,
                    string.IsNullOrWhiteSpace(snapshot.ProjectSpaceEndpointUri) ? null : snapshot.ProjectSpaceEndpointUri,
                    string.IsNullOrWhiteSpace(snapshot.ProjectFilePath) ? null : snapshot.ProjectFilePath);

                return await AppWindow.Instance.RestoreProjectStateWithoutConfirmationAsync(restoredProject);
            }
            catch (Exception ex)
            {
                var logger = FlowBloxLogManager.Instance.GetLogger();
                logger.Exception(ex);
                return false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _debugWindow?.Close();
                _assistantControl.ConfigurationRequested -= AssistantControl_ConfigurationRequested;
                _assistantControl.QuickStartRequested -= AssistantControl_QuickStartRequested;
                _assistantControl.AttachedToVisualTree -= AssistantControl_Attached;
                _viewModel.PropertyChanged -= AssistantViewModel_PropertyChanged;
                if (_viewModel != null)
                {
                    _viewModel.ChatViewModel.DebugToolsRequested -= ChatViewModel_DebugToolsRequested;
                }
            }

            base.Dispose(disposing);
        }

        private async void AssistantControl_QuickStartRequested(object sender, EventArgs e) =>
            await FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Shared.Interfaces.IComponentGuidanceService>()
                .ShowAsync(_viewModel.ChatViewModel, force: true);

        private void AssistantControl_Attached(object sender, Avalonia.VisualTreeAttachmentEventArgs e) => QueueAssistantQuickStart();

        private void AssistantViewModel_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AIAssistantViewModel.IsChatVisible))
                QueueAssistantQuickStart();
        }

        private void QueueAssistantQuickStart()
        {
            if (_quickStartScheduled || !_viewModel.IsChatVisible)
                return;
            _quickStartScheduled = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                _quickStartScheduled = false;
                if (!IsDisposed && _assistantControl.IsLoaded && _assistantControl.IsEffectivelyVisible && _viewModel.IsChatVisible)
                    _ = FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Shared.Interfaces.IComponentGuidanceService>()
                        .ShowAsync(_viewModel.ChatViewModel);
            }, Avalonia.Threading.DispatcherPriority.Loaded);
        }

        private async void AssistantControl_ConfigurationRequested(object sender, EventArgs e)
        {
            if (_viewModel == null)
            {
                return;
            }

            var configuration = _viewModel.GetConfiguration(out var loadError);
            if (!string.IsNullOrWhiteSpace(loadError))
            {
                DesktopDialogs.Messages.Show(loadError,
                    "AI Assistant Configuration",
                    MessageBoxButtons.Ok,
                    MessageBoxIcon.Warning);
                return;
            }

            var propertyWindow = new FlowBlox.UICore.Avalonia.Views.PropertyWindow(new PropertyWindowArgs(
                configuration,
                readOnly: false,
                canSave: true,
                detached: true))
            {
                Title = "AI Assistant Configuration",
                Height = 760,
                Width = 980
            };

            if (!await FlowBlox.AvaloniaDesktop.Services.NativeDialogHost.ShowAsync(propertyWindow))
            {
                return;
            }

            if (!_viewModel.SaveConfiguration(configuration, out var saveError))
            {
                DesktopDialogs.Messages.Show(saveError,
                    "AI Assistant Configuration",
                    MessageBoxButtons.Ok,
                    MessageBoxIcon.Error);
            }
        }

    }
}
