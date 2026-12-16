using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.UICore.Utilities;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using Texts = FlowBlox.UICore.Resources.ProjectLauncher;

namespace FlowBlox.AvaloniaDesktop.Services;

internal sealed class ProjectOpenSelectionService
{
    private readonly IMessageBoxService _messages;
    private readonly IAppNotificationService _notifications;
    private readonly IImage _workingIcon;
    private readonly IImage _projectSpaceIcon;

    public ProjectOpenSelectionService(
        IMessageBoxService messages,
        IImage workingIcon,
        IImage projectSpaceIcon,
        IAppNotificationService notifications = null)
    {
        _messages = messages;
        _notifications = notifications;
        _workingIcon = workingIcon;
        _projectSpaceIcon = projectSpaceIcon;
    }

    public async Task<ProjectShortcut> ResolveAsync(ProjectShortcut project)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (!string.IsNullOrWhiteSpace(project.ProjectFile)
            || string.IsNullOrWhiteSpace(project.ProjectSpaceGuid)
            || project.ProjectSpaceVersion.HasValue)
            return project;

        var directory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsProjectDir)?.Value;
        var localProjects = await Task.Run(() => project.FindLocalVariants(ReadLocalProjects(directory))
            .Where(candidate => !candidate.ProjectSpaceVersion.HasValue)
            .ToList());
        if (localProjects.Count == 0)
            return project;

        var messageKey = localProjects.Count == 1 ? "LocalVariantAvailable_Message" : "LocalVariantAvailable_MultipleMessage";
        var message = string.Format(FlowBloxResourceUtil.GetLocalizedString(messageKey, typeof(Texts)),
            project.Name, project.ProjectSpaceGuid);
        var comparison = await CompareLocalWorkingAsync(localProjects[0]);
        var comparisonText = ProjectStatePresentation.ProjectSpaceText(comparison.SaveState, comparison.Comparison);
        if (!string.IsNullOrEmpty(comparisonText))
        {
            var comparisonTone = comparison.Comparison switch
            {
                ProjectRemoteComparisonState.Conflict => "error",
                ProjectRemoteComparisonState.RemoteChanges => "warning",
                _ when comparison.SaveState == ProjectSpaceContentState.LocalChanges => "warning",
                _ => "neutral"
            };
            var comparisonMessage = string.Format(
                ProjectStatePresentation.Text("ChoiceStatus"),
                comparisonTone,
                comparisonText);
            message += "\n\n" + comparisonMessage;
        }
        var choices = new List<MessageBoxChoice>
        {
            new MessageBoxChoice
            {
                Id = "close",
                Text = FlowBloxResourceUtil.GetLocalizedString("Close", typeof(Texts))
            },
            new MessageBoxChoice
            {
                Id = "working",
                Text = FlowBloxResourceUtil.GetLocalizedString("LocalVariantAvailable_OpenWorking", typeof(Texts)),
                Icon = _workingIcon,
                IsDefault = true
            },
            new MessageBoxChoice
            {
                Id = "project-space",
                Text = FlowBloxResourceUtil.GetLocalizedString("LocalVariantAvailable_OpenProjectSpace", typeof(Texts)),
                Icon = _projectSpaceIcon
            }
        };
        var items = localProjects.Select(candidate => new MessageBoxItem
        {
            Name = candidate.Name,
            Description = Path.GetRelativePath(directory, candidate.ProjectFile),
            DescriptionToolTip = candidate.ProjectFile
        }).ToList();
        var result = await _messages.ShowChoiceAsync(message,
            FlowBloxResourceUtil.GetLocalizedString("LocalVariantAvailable_Title", typeof(Texts)), choices, items);
        return result switch
        {
            "working" => localProjects[0],
            "project-space" => project,
            _ => null
        };
    }

    private async Task<(ProjectSpaceContentState SaveState, ProjectRemoteComparisonState Comparison)> CompareLocalWorkingAsync(ProjectShortcut local)
    {
        var requested = false;
        var saveState = ProjectSpaceContentState.Unknown;
        var notificationId = "project.comparison.choice." + local.ProjectSpaceGuid;
        try
        {
            var localComparison = await Task.Run(() =>
            {
                var checkpoint = ProjectStateService.ReadLocalComparison(local.ProjectFile, out var filesChanged);
                return (Checkpoint: checkpoint, FilesChanged: filesChanged);
            });
            var state = localComparison.Checkpoint;
            if (state == null)
                return (saveState, ProjectRemoteComparisonState.Unknown);
            var hasLocalChanges = localComparison.FilesChanged
                || state.LocalPublishedFingerprint != state.ProjectSpaceFingerprint;
            saveState = hasLocalChanges
                ? ProjectSpaceContentState.LocalChanges
                : ProjectSpaceContentState.Saved;
            using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(8));
            var api = new FlowBloxWebApiService(local.ApiEndpoint);
            var token = FlowBloxAccountManager.Instance.GetUserToken(local.ApiEndpoint);
            requested = true;
            var response = await api.GetProjectAsync(new() { Guid = local.ProjectSpaceGuid }, token, timeout.Token);
            if (response?.Success != true || response.ResultObject == null)
                throw new InvalidOperationException(response?.ErrorMessage);
            _notifications?.Dismiss(notificationId);
            var comparison = ProjectStateService.CompareRevisions(
                state.BaselineRevision,
                response.ResultObject.Revision,
                saveState == ProjectSpaceContentState.LocalChanges);
            return (saveState, comparison);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to compare a local working before project source selection.", exception);
            if (requested)
            {
                _notifications?.Publish(new AppNotification
                {
                    Id = notificationId,
                    NotificationType = NotificationType.Warning,
                    Message = ProjectStatePresentation.Text("CheckFailed")
                });
            }
            return (saveState, ProjectRemoteComparisonState.Unknown);
        }
    }

    internal static IReadOnlyList<ProjectShortcut> ReadLocalProjects(string directory)
    {
        return ReadShortcutFiles(LocalProjectFiles.Enumerate(directory));
    }

    internal static IReadOnlyList<ProjectShortcut> ReadShortcutFiles(IEnumerable<string> files)
    {
        var projects = new List<ProjectShortcut>();
        foreach (var file in files)
        {
            if (!File.Exists(file))
                continue;
            try
            {
                projects.Add(ProjectShortcut.FromFile(file));
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn($"Failed to read launcher project metadata from '{file}'.", exception);
            }
        }
        return projects.OrderBy(project => project.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
