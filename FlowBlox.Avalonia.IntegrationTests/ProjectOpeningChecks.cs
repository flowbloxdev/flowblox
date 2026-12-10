using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Dialogs;
using FlowBlox.AvaloniaDesktop.Persistence.RecentProjects;
using FlowBlox.AvaloniaDesktop.ViewModels;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.ViewModels.PSProjects;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckSharedProjectOpeningAsync(Action<bool, string> check, string directory)
    {
        var current = new FlowBloxProject { ProjectName = "Current project before confirmed close" };
        check(await _window.RestoreProjectStateWithoutConfirmationAsync(current), "A current project is active before PS opening checks");

        foreach (var menuField in new[] { "itmOpenFromProjectSpace", "itmFbProjects" })
        {
            var menu = (MenuEntry)_window.GetType().GetField(menuField, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_window);
            menu.Execute(null);
            var menuConfirmation = await WaitForProjectOpeningDialogAsync();
            check(!menuConfirmation.GetVisualDescendants().OfType<StackPanel>().Any(panel => panel.Name == "MessageItems")
                    && ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject),
                $"{menuField} asks for project-switch confirmation before the PS picker and preserves the active project");
            menuConfirmation.FindControl<Button>("Negative").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            check(ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject)
                    && !_window.OwnedWindows.OfType<MessageBoxWindow>().Any(),
                $"Declining {menuField} cancels without closing the project");
        }

        var beforeOpenCount = 0;
        ProjectShortcut lastTarget = null;
        EventHandler<ProjectOpeningEventArgs> beforeOpen = (_, args) =>
        {
            beforeOpenCount++;
            lastTarget = args.Project;
            check(IsProjectDashboardVisible(), "BeforeOpen is consumed synchronously and closes the previous project before loading");
        };
        _window.ProjectOpening.BeforeOpen += beforeOpen;
        try
        {
            var remoteOnly = new ProjectShortcut { ProjectSpaceGuid = Guid.NewGuid().ToString() };
            var loaded = false;
            var pending = _window.ConfirmProjectSwitchAndOpenAsync(async () =>
            {
                check(ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject),
                    "Confirming the initial switch warning leaves the project active until a concrete open is committed");
                loaded = await _window.ProjectOpening.OpenAsync(remoteOnly, selected =>
                {
                    check(beforeOpenCount == 1 && ReferenceEquals(selected, remoteOnly) && IsProjectDashboardVisible(),
                        "Opening without a local working raises BeforeOpen once immediately before the loader");
                    return Task.FromResult(true);
                });
            });
            var confirmation = await WaitForProjectOpeningDialogAsync();
            confirmation.FindControl<Button>("Affirmative").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;
            check(loaded && beforeOpenCount == 1, "A committed remote open completes through the service without a special close branch");

            check(await _window.RestoreProjectStateWithoutConfirmationAsync(current), "A current project is restored for cancellation checks");
            var projectDirectory = Path.Combine(directory, "shared-opening-projects");
            Directory.CreateDirectory(projectDirectory);
            FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsProjectDir).PersistentValue = projectDirectory;
            var guid = Guid.NewGuid().ToString();
            var local = new FlowBloxProject
            {
                ProjectName = "Local working from any PS entry",
                ProjectDescription = "Local edits preserved",
                ProjectSpaceGuid = guid,
                ProjectSpaceEndpointUri = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value
            };
            var file = Path.GetFullPath(Path.Combine(projectDirectory, "working.fbprj"));
            local.Save(file);
            var selection = new PSProjectSelection(new FbProjectResult { Guid = guid, Name = "Remote title" });
            pending = _window.ConfirmProjectSwitchAndOpenAsync(() => _window.OpenProjectSpaceSelectionAsync(selection));
            confirmation = await WaitForProjectOpeningDialogAsync();
            confirmation.FindControl<Button>("Affirmative").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var chooser = await WaitForProjectOpeningDialogAsync();
            check(chooser.GetVisualDescendants().OfType<StackPanel>().Any(panel => panel.Name == "MessageItems")
                    && ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject) && beforeOpenCount == 1,
                "Working/PS source selection leaves the current project loaded and does not raise BeforeOpen");
            chooser.FindControl<WrapPanel>("Actions").Children.OfType<Button>().Single(button => Equals(button.Tag, "close"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;
            check(ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject) && beforeOpenCount == 1,
                "Canceling the later source choice preserves the current project and never raises BeforeOpen");

            var openRecent = _window.GetType().GetMethod("OpenRecentProjectAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            pending = (Task)openRecent.Invoke(_window, new object[] { new RecentProjectEntry
            {
                ProjectName = "Remote recent title",
                ProjectSpaceGuid = guid,
                ApiEndpoint = local.ProjectSpaceEndpointUri
            } });
            confirmation = await WaitForProjectOpeningDialogAsync();
            confirmation.FindControl<Button>("Affirmative").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            chooser = await WaitForProjectOpeningDialogAsync();
            check(ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject),
                "Recent/dashboard opening preserves the project until the final source choice too");
            chooser.FindControl<WrapPanel>("Actions").Children.OfType<Button>().Single(button => Equals(button.Tag, "working"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;
            var opened = FlowBloxProjectManager.Instance.ActiveProject;
            check(beforeOpenCount == 2 && lastTarget.ProjectFile == file
                    && opened.ProjectName == local.ProjectName && opened.ProjectDescription == local.ProjectDescription
                    && FlowBloxProjectManager.Instance.ActiveProjectPath == file
                    && !_window.OwnedWindows.OfType<MessageBoxWindow>().Any(),
                "A final local choice raises BeforeOpen exactly once and loads the selected file without a second selection");

            var pinned = new ProjectShortcut { ProjectSpaceGuid = guid, ProjectSpaceVersion = 7 };
            var attempted = await _window.ProjectOpening.OpenAsync(pinned, selected =>
            {
                check(beforeOpenCount == 3 && selected.ProjectSpaceVersion == 7,
                    "A pinned stable bypasses working selection and reaches the loader with one BeforeOpen event");
                return Task.FromResult(false);
            });
            check(!attempted && IsProjectDashboardVisible(),
                "A failed committed load leaves the dashboard after BeforeOpen has closed the old project");
        }
        finally
        {
            _window.ProjectOpening.BeforeOpen -= beforeOpen;
        }
    }

    private bool IsProjectDashboardVisible() =>
        FlowBloxProjectManager.Instance.ActiveProject == null
        && FlowBloxProjectManager.Instance.ActiveProjectPath == null
        && _window.FindControl<Control>("Welcome").IsVisible
        && _window.FindControl<ScrollViewer>("Shortcuts").IsVisible;

    private async Task<MessageBoxWindow> WaitForProjectOpeningDialogAsync()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var dialog = _window.OwnedWindows.OfType<MessageBoxWindow>().SingleOrDefault();
            if (dialog != null)
                return dialog;
            await Task.Delay(50);
        }
        throw new InvalidOperationException("Project opening did not show its expected dialog.");
    }
}
