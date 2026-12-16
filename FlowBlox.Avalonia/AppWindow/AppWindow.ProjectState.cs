using System;
using System.ComponentModel;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Commands;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private ProjectContentObserver _projectContentObserver;

    private void ObserveProjectState(FlowBloxProject previous, FlowBloxProject project)
    {
        _projectContentObserver?.Dispose();
        _projectContentObserver = null;
        if (previous != null)
        {
            previous.State.CancelCheck();
            previous.State.PropertyChanged -= ProjectStateChanged;
            _appNotificationService.Dismiss(ProjectComparisonNotificationId(previous));
        }
        if (project == null)
            return;
        project.State.PropertyChanged += ProjectStateChanged;
        _projectContentObserver = new ProjectContentObserver(project, () => !IsRuntimeActive && !_runtimeStateService.IsExternalProjectEditActive);
        UpdateUI_ProjectName();
        _ = CheckProjectStateAsync(project);
    }

    private void ProjectStateChanged(object sender, PropertyChangedEventArgs args)
    {
        BeginInvoke(new Action(UpdateUI_ProjectName));
    }

    private async Task CheckProjectStateAsync(FlowBloxProject project)
    {
        if (string.IsNullOrWhiteSpace(project.ProjectSpaceGuid) || project.ProjectSpaceVersion.HasValue)
            return;
        try
        {
            var endpoint = project.ProjectSpaceEndpointUri;
            var token = FlowBloxAccountManager.Instance.GetUserToken(endpoint);
            
            await project.State.CheckRemoteAsync(new FlowBloxWebApiService(endpoint), token);
            
            if (ReferenceEquals(project, FlowBloxProjectManager.Instance.ActiveProject) && 
                project.State.ComparisonError == null && 
                project.State.RemoteComparisonState != ProjectRemoteComparisonState.Checking)
            {
                _appNotificationService.Dismiss(ProjectComparisonNotificationId(project));
            }
        }
        catch (Exception exception)
        {
            if (!ReferenceEquals(project, FlowBloxProjectManager.Instance.ActiveProject))
                return;
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to compare the active Project Space working revision.", exception);
            _appNotificationService.Publish(new AppNotification
            {
                Id = ProjectComparisonNotificationId(project),
                NotificationType = NotificationType.Warning,
                Message = ProjectStatePresentation.Text("CheckFailed"),
                UiActions =
                [
                    new NotificationUiAction
                    {
                        Id = "project.comparison.retry",
                        Text = ProjectStatePresentation.Text("Retry"),
                        Command = new AsyncActionCommand(() => CheckProjectStateAsync(project))
                    }
                ]
            });
        }
    }

    private static string ProjectComparisonNotificationId(FlowBloxProject project) => "project.comparison." + project.ProjectGuid;
}
