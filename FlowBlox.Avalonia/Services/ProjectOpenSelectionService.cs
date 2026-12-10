using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using Texts = FlowBlox.UICore.Resources.ProjectLauncher;

namespace FlowBlox.AvaloniaDesktop.Services;

internal sealed class ProjectOpenSelectionService
{
    private readonly IMessageBoxService _messages;
    private readonly IImage _workingIcon;
    private readonly IImage _projectSpaceIcon;

    public ProjectOpenSelectionService(IMessageBoxService messages, IImage workingIcon, IImage projectSpaceIcon)
    {
        _messages = messages;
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

    internal static IReadOnlyList<ProjectShortcut> ReadLocalProjects(string directory)
    {
        if (!Directory.Exists(directory))
            return Array.Empty<ProjectShortcut>();

        var files = Directory.EnumerateFiles(directory, "*.fbprj", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        });
        return ReadShortcutFiles(files);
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
