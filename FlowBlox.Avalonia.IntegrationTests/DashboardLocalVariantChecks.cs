using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Dialogs;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckDashboardLocalVariantAsync(Action<bool, string> check, string directory)
    {
        var remote = new ProjectShortcut
        {
            Name = "Remote project",
            ProjectSpaceGuid = Guid.NewGuid().ToString(),
            ApiEndpoint = "https://projects.example/api"
        };
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsProjectDir);
        var originalDirectory = option.PersistentValue;
        var resolve = _window.ProjectOpenSelection;
        try
        {
            foreach (var scenario in new[]
            {
                (Versions: new int?[] { null }, Choice: "working", Expected: (int?)null),
                (Versions: new int?[] { null }, Choice: "project-space", Expected: (int?)null),
                (Versions: new int?[] { 2, 7 }, Choice: "project-space", Expected: (int?)null),
                (Versions: new int?[] { 7 }, Choice: "project-space", Expected: (int?)null),
                (Versions: new int?[] { 2, null, 7 }, Choice: "working", Expected: (int?)null),
                (Versions: new int?[] { 2, null, 7 }, Choice: "project-space", Expected: (int?)null),
                (Versions: new int?[] { 2, null, 7 }, Choice: "close", Expected: (int?)null),
                (Versions: new int?[] { null }, Choice: "window-close", Expected: (int?)null)
            })
            {
                var projectDirectory = Path.Combine(directory, "local-variant-projects", Guid.NewGuid().ToString("N"));
                var nestedDirectory = Path.Combine(projectDirectory, "nested");
                Directory.CreateDirectory(nestedDirectory);
                foreach (var version in scenario.Versions)
                {
                    var project = new FlowBloxProject
                    {
                        ProjectName = version.HasValue ? $"Stable project {version}" : "Working project",
                        ProjectDescription = "Changes available only in the local file",
                        ProjectSpaceGuid = remote.ProjectSpaceGuid,
                        ProjectSpaceVersion = version,
                        ProjectSpaceEndpointUri = remote.ApiEndpoint
                    };
                    project.Save(Path.Combine(nestedDirectory, $"hybrid-{version?.ToString() ?? "working"}.fbprj"));
                }
                option.PersistentValue = projectDirectory;
                var pinned = new ProjectShortcut
                {
                    ProjectSpaceGuid = remote.ProjectSpaceGuid,
                    ProjectSpaceVersion = 7,
                    ApiEndpoint = remote.ApiEndpoint
                };
                check(ReferenceEquals(await resolve.ResolveAsync(pinned), pinned),
                    "Explicit stable selection bypasses local working discovery and confirmation");
                var pending = resolve.ResolveAsync(remote);
                MessageBoxWindow dialog = null;
                for (var attempt = 0; attempt < 100 && dialog == null; attempt++)
                {
                    await Task.Delay(50);
                    dialog = _window.OwnedWindows.OfType<MessageBoxWindow>().SingleOrDefault();
                    if (pending.IsCompleted)
                        break;
                }
                if (!scenario.Versions.Contains(null))
                {
                    check(dialog == null && ReferenceEquals(await pending, remote),
                        "Stable-only local files do not prompt or redirect Project Space opening");
                    continue;
                }
                check(dialog != null, "PS opening discovers local working copies in subdirectories and shows one dialog");
                var rows = dialog.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Name == "MessageItems");
                check(rows.Children.Count == scenario.Versions.Count(version => !version.HasValue),
                    "The dialog lists working copies and excludes stable files");
                foreach (var row in rows.Children.Cast<global::Avalonia.Controls.Grid>())
                {
                    var labels = row.Children.OfType<SelectableTextBlock>().ToList();
                    var path = labels.Single(label => !label.Text.StartsWith("- "));
                    check(labels.Any(label => label.Text == "- Working project")
                            && !Path.IsPathRooted(path.Text)
                            && File.Exists(Path.Combine(projectDirectory, path.Text))
                            && Equals(ToolTip.GetTip(path), Path.GetFullPath(Path.Combine(projectDirectory, path.Text))),
                        "Each working copy shows its relative file path with the full path in a tooltip");
                    check(!row.GetVisualDescendants().OfType<Border>().Any(),
                        "Working rows contain no state badges");
                }
                var actions = dialog.FindControl<WrapPanel>("Actions").Children.OfType<Button>().ToList();
                check(actions.Any(button => Equals(button.Tag, "working")) == scenario.Versions.Contains(null)
                        && !actions.Any(button => Equals(button.Tag, "stable"))
                        && actions.Any(button => Equals(button.Tag, "project-space"))
                        && actions.Any(button => Equals(button.Tag, "close")),
                    "Only available local choices are offered alongside the Project Space retrieval action");
                check(Equals(actions.Last().Tag, "project-space")
                        && Equals(actions.Single(button => button.IsDefault).Tag, scenario.Versions.Contains(null) ? "working" : "project-space"),
                    "Project Space stays on the right while working remains the default when available");
                var blocks = dialog.FindControl<StackPanel>("MessageBlocks");
                check(!blocks.Children.OfType<global::Avalonia.Controls.Grid>().Any(),
                    "The working selection has no stable warning");
                check(blocks.Children.OfType<SelectableTextBlock>().Any(label =>
                        string.Concat(label.Inlines.OfType<global::Avalonia.Controls.Documents.Run>().Select(run => run.Text))
                            .Contains(remote.ProjectSpaceGuid)),
                    "The dialog displays the Project Space GUID");
                await Task.Delay(100);
                using (var image = new global::Avalonia.Media.Imaging.RenderTargetBitmap(
                    new global::Avalonia.PixelSize((int)dialog.Bounds.Width, (int)dialog.Bounds.Height)))
                {
                    image.Render(dialog);
                    image.Save(Path.Combine(directory, $"local-variants-{scenario.Versions.Length}-{scenario.Choice}.png"));
                }
                if (scenario.Choice == "window-close")
                    dialog.Close();
                else
                    actions.Single(button => Equals(button.Tag, scenario.Choice)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var selected = await pending;
                if (scenario.Choice is "close" or "window-close")
                {
                    check(selected == null, "Closing the selection cancels opening without fetching from Project Space");
                }
                else if (scenario.Choice == "project-space")
                {
                    check(ReferenceEquals(selected, remote) && string.IsNullOrEmpty(selected.ProjectFile),
                        "Project Space action preserves the original shortcut for existing cached retrieval");
                }
                else
                {
                    var loaded = await selected.LoadAsync();
                    check(loaded.ProjectSpaceVersion == scenario.Expected
                            && loaded.ProjectDescription == "Changes available only in the local file",
                        "Local actions load the working file with its local changes");
                }
            }
            option.PersistentValue = Path.Combine(directory, "missing-project-directory");
            var unmatched = await resolve.ResolveAsync(remote);
            check(ReferenceEquals(unmatched, remote) && !_window.OwnedWindows.OfType<MessageBoxWindow>().Any(),
                "Local variants outside the configured project directory do not prompt or redirect opening");
            await CheckSharedProjectOpeningAsync(check, directory);
        }
        finally
        {
            foreach (var dialog in _window.OwnedWindows.OfType<MessageBoxWindow>().ToList())
                dialog.Close();
            option.PersistentValue = originalDirectory;
        }
    }

}
