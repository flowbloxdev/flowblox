using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using FlowBlox.AvaloniaDesktop.Interop;
using FlowBlox.AvaloniaDesktop.Persistence.RecentProjects;
using FlowBlox.AvaloniaDesktop.ViewModels;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.DistributedData;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Views;
using Texts = FlowBlox.UICore.Shared.Resources.ProjectLauncherTexts;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    public ObservableCollection<ProjectShortcutSection> ShortcutSections { get; } = new();
    private readonly DispatcherTimer _shortcutTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _refreshingShortcuts;
    private bool _shortcutRefreshPending;
    private bool _shortcutsClosed;

    private void InitializeShortcuts()
    {
        this.FindControl<ItemsControl>("ShortcutBoxes").ItemsSource = ShortcutSections;
        InitializeShortcutLayout();
        InitializeDashboardVisibility();
        _shortcutTimer.Tick += ShortcutTimer_Tick;
        ProjectSpaceFavorites.Instance.Changed += Favorites_Changed;
        ProjectExecutions.Instance.ExecutionCompleted += Execution_Completed;
        Activated += Shortcuts_Activated;
        _shortcutTimer.Start();
        _ = RefreshShortcutsAsync();
    }

    private void DisposeShortcuts()
    {
        DisposeShortcutLayout();
        _shortcutsClosed = true;
        _shortcutTimer.Stop();
        _shortcutTimer.Tick -= ShortcutTimer_Tick;
        ProjectSpaceFavorites.Instance.Changed -= Favorites_Changed;
        ProjectExecutions.Instance.ExecutionCompleted -= Execution_Completed;
        Activated -= Shortcuts_Activated;
    }

    private void Favorites_Changed(object sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => _ = RefreshShortcutsAsync());

    private void Shortcuts_Activated(object sender, EventArgs e) => _ = RefreshShortcutsAsync();

    private async void ShortcutTimer_Tick(object sender, EventArgs e)
    {
        if (_refreshingShortcuts || _shortcutsClosed)
            return;
        try
        {
            if (await Task.Run(() => ProjectExecutions.Instance.Refresh()))
                await RefreshShortcutsAsync();
        }
        catch (Exception exception)
        {
            _shortcutTimer.Stop();
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to refresh launcher executions.", exception);
        }
    }

    private async Task RefreshShortcutsAsync()
    {
        if (_shortcutsClosed)
            return;
        if (_refreshingShortcuts)
        {
            _shortcutRefreshPending = true;
            return;
        }
        _refreshingShortcuts = true;
        _ownProjectsRefreshVersion++;
        try
        {
            var sections = await Task.Run(BuildShortcutSections);
            if (_shortcutsClosed)
                return;
            if (_ownProjectsSection != null)
            {
                var index = sections.FindIndex(section => section.TechnicalName == "Executions");
                sections.Insert(index < 0 ? sections.Count : index, _ownProjectsSection);
            }
            var favorites = sections.FirstOrDefault(section => section.TechnicalName == "Favorites");
            if (favorites != null)
            {
                sections.Remove(favorites);
                sections.Insert(0, favorites);
            }
            foreach (var section in ShortcutSections.ToList())
            {
                if (!sections.Any(incoming => incoming.TechnicalName == section.TechnicalName))
                    ShortcutSections.Remove(section);
            }
            for (var index = 0; index < sections.Count; index++)
                SynchronizeShortcutSection(sections[index], index);
            _ = RefreshOwnProjectShortcutsAsync();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to load project launcher shortcuts.", exception);
        }
        finally
        {
            _refreshingShortcuts = false;
            if (_shortcutRefreshPending)
            {
                _shortcutRefreshPending = false;
                _ = RefreshShortcutsAsync();
            }
        }
    }

    private List<ProjectShortcutSection> BuildShortcutSections()
    {
        var sections = new List<ProjectShortcutSection>();
        var projectDirectory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsProjectDir)?.Value;
        var localFiles = Directory.Exists(projectDirectory)
            ? Directory.EnumerateFiles(projectDirectory, "*.fbprj", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            })
            : Enumerable.Empty<string>();
        AddShortcutSection(sections, "LocalProjects", Texts.Get("LocalProjects"), ReadShortcutFiles(localFiles));

        var recent = RecentProjectsManager.Instance.GetRecentProjects().Select(x => new ProjectShortcut
        {
            Name = string.IsNullOrWhiteSpace(x.ProjectName) ? Path.GetFileNameWithoutExtension(x.ProjectFilePath) : x.ProjectName,
            ProjectFile = x.ProjectFilePath,
            ProjectSpaceGuid = x.ProjectSpaceGuid,
            ApiEndpoint = x.ApiEndpoint
        });
        AddShortcutSection(sections, "RecentProjects", Texts.Get("RecentProjects"), recent);

        var examples = DistributedDataCatalog.GetDataTypes()
            .FirstOrDefault(x => string.Equals(x.Name, DistributedDataCatalog.ExampleProjectType, StringComparison.OrdinalIgnoreCase));
        if (examples != null)
            AddShortcutSection(sections, "Examples", Texts.Get("Examples"), ReadShortcutFiles(examples.FileNames
                .Select(x => DistributedDataCatalog.ResolvePath(examples.Name, x))));

        try
        {
            AddShortcutSection(sections, "Favorites", Texts.Get("Favorites"), ProjectSpaceFavorites.Instance.GetAll());
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to read launcher favorites.", exception);
        }
        try
        {
            var executions = ProjectExecutions.Instance.GetAll().Select(x => CreateShortcutItem(x.Project, x)).ToList();
            AddShortcutSection(sections, "Executions", Texts.Get("Executions"), executions);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to read launcher executions.", exception);
        }
        return sections;
    }

    private static IReadOnlyList<ProjectShortcut> ReadShortcutFiles(IEnumerable<string> files)
    {
        var shortcuts = new List<ProjectShortcut>();
        foreach (var file in files)
        {
            if (!File.Exists(file))
                continue;
            try
            {
                shortcuts.Add(ProjectShortcut.FromFile(file));
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn($"Failed to read launcher project metadata from '{file}'.", exception);
            }
        }
        return shortcuts.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private void AddShortcutSection(List<ProjectShortcutSection> sections, string technicalName, string title, IEnumerable<ProjectShortcut> projects) =>
        AddShortcutSection(sections, technicalName, title, projects.Select(x => CreateShortcutItem(x)).ToList());

    private void AddShortcutSection(List<ProjectShortcutSection> sections, string technicalName, string title, List<ProjectShortcutItem> items)
    {
        if (items.Count == 0)
            return;
        var iconWidth = items.Any(x => !x.IsExecution && x.IsLocal && x.IsOnline) ? 36 : 16;
        foreach (var item in items)
            item.IconWidth = iconWidth;
        ProjectShortcutSection section = technicalName is "RecentProjects" or "Favorites"
            ? new ResettableProjectShortcutSection(() => _ = ResetShortcutListAsync(technicalName), () => HideShortcutBox(technicalName))
            : new ProjectShortcutSection(() => HideShortcutBox(technicalName));
        section.TechnicalName = technicalName;
        section.Title = title;
        section.Items = items;
        sections.Add(section);
    }

    private ProjectShortcutSection SynchronizeShortcutSection(ProjectShortcutSection incoming, int index)
    {
        var existing = ShortcutSections.FirstOrDefault(section => section.TechnicalName == incoming.TechnicalName);
        if (existing == null)
        {
            ShortcutSections.Insert(index, incoming);
            return incoming;
        }

        if (!ReferenceEquals(existing, incoming))
            existing.Items = incoming.Items;
        var oldIndex = ShortcutSections.IndexOf(existing);
        if (oldIndex != index)
            ShortcutSections.Move(oldIndex, index);
        return existing;
    }

    private async Task ResetShortcutListAsync(string technicalName)
    {
        try
        {
            if (technicalName == "Favorites")
                ProjectSpaceFavorites.Instance.Clear();
            else if (technicalName == "RecentProjects")
            {
                RecentProjectsManager.Instance.Clear();
                RefreshRecentProjectsMenu();
            }
            await RefreshShortcutsAsync();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to reset a dashboard project list.", exception);
            DesktopDialogs.Messages.Show(string.Format(Texts.Get("Error"), exception.Message), Texts.Get("Title"),
                MessageBoxButtons.Ok, MessageBoxIcon.Error);
        }
    }

    private ProjectShortcutItem CreateShortcutItem(ProjectShortcut project, ProjectExecutionEntry execution = null)
    {
        var status = execution == null ? string.Empty
            : execution.IsRunning ? Texts.Get("Running") : execution.Response?.Success == true ? Texts.Get("Succeeded") : Texts.Get("Failed");
        var item = new ProjectShortcutItem
        {
            Project = project,
            Execution = execution,
            Detail = execution == null ? string.Join(Environment.NewLine, project.Name, project.ProjectFile, project.ApiEndpoint) :
                $"{status} - {execution.StartedUtc.ToLocalTime():g}",
            OpenText = execution == null ? Texts.Get("Open") : FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString(
                "ViewExecution", typeof(Texts)),
            RunText = Texts.Get("Execute"),
            RemoveText = Texts.Get("Remove")
        };
        item.OpenCommand = new RelayCommand(() => _ = OpenShortcutAsync(item, execute: false));
        item.RunCommand = new RelayCommand(() => _ = OpenShortcutAsync(item, execute: true));
        item.RemoveCommand = new RelayCommand(() => RemoveExecution(item));
        return item;
    }

    private async Task OpenShortcutAsync(ProjectShortcutItem item, bool execute)
    {
        try
        {
            if (item.Execution != null)
                await NativeDialogHost.ShowAsync(new FlowBlox.UICore.Avalonia.Views.ProjectExecutionWindow(item.Execution));
            else if (execute)
            {
                var project = await item.Project.LoadAsync();
                var projectNames = ShortcutSections
                    .SelectMany(section => section.Items)
                    .Where(shortcut => !shortcut.IsExecution)
                    .Select(shortcut => shortcut.Project.Name);
                await NativeDialogHost.ShowAsync(new FlowBlox.UICore.Avalonia.Views.ProjectExecutionWindow(item.Project, project, projectNames: projectNames));
            }
            else
            {
                await OpenRecentProjectAsync(new RecentProjectEntry
                {
                    ProjectName = item.Project.Name,
                    ProjectFilePath = item.Project.ProjectFile,
                    ProjectSpaceGuid = item.Project.ProjectSpaceGuid,
                    ApiEndpoint = item.Project.ApiEndpoint
                });
            }
        }
        catch (FlowBlox.Core.Exceptions.ProjectSpaceLoginRequiredException)
        {
            await ShowProjectSpaceLoginHintAsync();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to open a project launcher item.", exception);
            DesktopDialogs.Messages.Show(string.Format(Texts.Get("Error"), exception.Message), Texts.Get("Title"),
                MessageBoxButtons.Ok, MessageBoxIcon.Error);
        }
        await RefreshShortcutsAsync();
    }

    private void RemoveExecution(ProjectShortcutItem item)
    {
        try
        {
            ProjectExecutions.Instance.Remove(item.Execution.Id);
            _ = RefreshShortcutsAsync();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to remove a launcher execution.", exception);
        }
    }
}
