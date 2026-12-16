using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using FlowBlox.AvaloniaDesktop.Resources;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core;
using FlowBlox.UICore.ViewModels.PSProjects;
using FlowBlox.UICore.Views;
using SkiaSharp;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private ProjectOpenSelectionService _projectOpenSelection;
    private ProjectOpenService _projectOpenService;

    internal ProjectOpenSelectionService ProjectOpenSelection => _projectOpenSelection ??= new ProjectOpenSelectionService(
        DesktopDialogs.Messages,
        CreateMenuSvgIcon(FlowBloxIcons.file_document_edit_outline, SKColor.Parse("#82C5FF")),
        LoadAsset("project-space-16.png"),
        _appNotificationService);

    internal ProjectOpenService ProjectOpening
    {
        get
        {
            if (_projectOpenService == null)
            {
                _projectOpenService = new ProjectOpenService(
                    ProjectOpenSelection,
                    () => !IsProjectEditingReadOnly && !_isReloadingFromProjectSpace);
                _projectOpenService.BeforeOpen += ProjectOpening_BeforeOpen;
            }
            return _projectOpenService;
        }
    }

    private void ProjectOpening_BeforeOpen(object sender, ProjectOpeningEventArgs e) => CloseProject();

    private async Task<bool> LoadSelectedProjectAsync(ProjectShortcut project)
    {
        if (!string.IsNullOrWhiteSpace(project.ProjectFile))
        {
            _recentProjectPath = project.ProjectFile;
            _recentProjectSpaceGuid = string.Empty;
            return await TryOpenProjectAsync(() =>
            {
                var loaded = FlowBloxProject.FromFile(project.ProjectFile);
                FlowBloxProjectManager.Instance.ActiveProjectPath = project.ProjectFile;
                return loaded;
            }, projectFilePath: project.ProjectFile);
        }

        _recentProjectPath = string.Empty;
        _recentProjectSpaceGuid = project.ProjectSpaceGuid;
        var endpoint = string.IsNullOrWhiteSpace(project.ApiEndpoint)
            ? FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value
            : project.ApiEndpoint;
        var api = new FlowBloxWebApiService(endpoint);
        var token = FlowBloxAccountManager.Instance.GetUserToken(endpoint);
        return await TryOpenProjectAsync(() =>
        {
            var loaded = Task.Run(() => FlowBloxProject.FromProjectSpaceGuidAsync(
                project.ProjectSpaceGuid, project.ProjectSpaceVersion, token, api)).GetAwaiter().GetResult();
            FlowBloxProjectManager.Instance.ActiveProjectPath = null;
            return loaded;
        },
        projectSpaceGuid: project.ProjectSpaceGuid,
        projectSpaceVersion: project.ProjectSpaceVersion,
        projectSpaceEndpoint: endpoint);
    }

    internal async Task ConfirmProjectSwitchAndOpenAsync(Func<Task> openProjectAction)
    {
        ArgumentNullException.ThrowIfNull(openProjectAction);
        var currentProject = FlowBloxProjectManager.Instance.ActiveProject;
        if (currentProject != null)
        {
            var message = string.Format(FlowBloxResourceUtil.GetLocalizedString(
                "AppWindow_OpenProjectConfirm_Message", typeof(FlowBloxMainUITexts)), currentProject.ProjectName)
                + "\r\n\r\n:::box info alert\r\n"
                + FlowBloxResourceUtil.GetLocalizedString("AppWindow_SaveReminder_Message", typeof(FlowBloxMainUITexts))
                + "\r\n:::";
            var result = await DesktopDialogs.Messages.ShowAsync(
                message,
                FlowBloxResourceUtil.GetLocalizedString("AppWindow_OpenProjectConfirm_Title", typeof(FlowBloxMainUITexts)),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (result != MessageBoxResult.Yes)
                return;
        }

        // Selection may still be canceled; the service's BeforeOpen event owns the actual teardown.
        await Dispatcher.UIThread.InvokeAsync(openProjectAction, DispatcherPriority.Background);
    }

    private async Task OpenProjectSpacePickerAsync()
    {
        var dialog = new PSProjectsWindow(
            loadRemoteData: true,
            allowProjectOpen: !IsProjectEditingReadOnly && !_isReloadingFromProjectSpace);
        WpfDialogHost.ShowDialog(dialog, this);
        if (dialog.DialogResult == true && dialog.Tag is PSProjectSelection selection)
            await ConfirmProjectSwitchAndOpenAsync(() => OpenProjectSpaceSelectionAsync(selection));
    }

    internal async Task OpenProjectSpaceSelectionAsync(PSProjectSelection selection)
    {
        if (selection?.Project == null || string.IsNullOrWhiteSpace(selection.Project.Guid))
            return;

        await OpenProjectFromProjectSpaceAsync(
            selection.Project.Guid,
            selection.Version?.VersionNumber,
            projectName: selection.Project.Name);
    }
}
