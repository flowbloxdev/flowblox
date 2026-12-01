using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Persistence.Dashboard;
using FlowBlox.Core.Util;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckDashboardSizingAsync(Action<bool, string> check, string directory)
    {
        await Task.Delay(500);
        _window.Width = 1420;
        _window.Height = 1000;
        var rows = Enumerable.Range(1, 22)
            .Select(index => new FlowBlox.AvaloniaDesktop.ViewModels.ProjectShortcutItem
            {
                Project = new FlowBlox.Core.Models.Project.Launcher.ProjectShortcut
                {
                    Name = index == 22 ? new string('W', 100) : $"Demo project {index}",
                    ProjectFile = "demo.fbprj"
                }
            }).ToList();
        _window.ShortcutSections.Clear();
        foreach (var name in new[] { "LocalProjects", "RecentProjects", "Examples", "Favorites", "Executions" })
            _window.ShortcutSections.Add(new FlowBlox.AvaloniaDesktop.ViewModels.ProjectShortcutSection
            {
                TechnicalName = "test." + name,
                Title = name,
                Items = rows
            });
        await Task.Delay(150);
        var option = FlowBloxOptions.GetOptionInstance().GetOption(DashboardLayoutStore.OptionName);
        var original = option.PersistentValue;
        try
        {
            var boxes = _window.FindControl<ItemsControl>("ShortcutBoxes");
            var list = boxes.GetVisualDescendants().OfType<ListBox>().First();
            var viewer = list.GetVisualDescendants().OfType<ScrollViewer>().First();
            check(viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled
                && viewer.Extent.Width <= viewer.Viewport.Width + 1
                && viewer.Extent.Height > viewer.Viewport.Height,
                "Long project names fit the dashboard box without horizontal scrolling while vertical scrolling remains available");
            var section = _window.ShortcutSections.First();
            var widthGrip = boxes.GetVisualDescendants().OfType<Thumb>()
                .Single(thumb => thumb.Name == "ResizeBoxWidth" && ReferenceEquals(thumb.DataContext, section));
            widthGrip.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragStartedEvent, Vector = new Vector(2, 2) });
            widthGrip.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragDeltaEvent, Vector = new Vector(80, 0) });
            widthGrip.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragCompletedEvent });
            await Task.Delay(100);
            check(Math.Abs(section.Width - 400) < 1 && _window.ShortcutSections.Skip(1).All(item => item.Width == 320),
                "Dragging the right border changes only that box width");
            var heightGrip = boxes.GetVisualDescendants().OfType<Thumb>()
                .Last(thumb => thumb.Name == "ResizeBoxHeight");
            var start = heightGrip.TranslatePoint(new Point(2, 2), _window).Value;
            heightGrip.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragStartedEvent, Vector = new Vector(2, 2) });
            foreach (var distance in new[] { 30d, 60d })
            {
                var local = _window.TranslatePoint(start + new Vector(0, distance), heightGrip).Value;
                heightGrip.RaiseEvent(new VectorEventArgs
                {
                    RoutedEvent = Thumb.DragDeltaEvent,
                    Vector = local - new Point(2, 2)
                });
                await Task.Delay(80);
            }
            heightGrip.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragCompletedEvent });
            check(_window.ShortcutSections.All(item => Math.Abs(item.Height - 300) < 1),
                "Dragging a lower-row border resizes every box equally without layout-induced drift");
            var loaded = DashboardLayoutStore.Load();
            check(loaded.Height == 300 && loaded.Widths[section.TechnicalName] == 400,
                "Dashboard sizes round-trip through FlowBloxOptions using technical section names");
            var title = section.Title;
            var name = section.TechnicalName;
            var items = section.Items;
            _window.ShortcutSections.Remove(section);
            _window.ShortcutSections.Insert(0, new FlowBlox.AvaloniaDesktop.ViewModels.ProjectShortcutSection
            {
                TechnicalName = name,
                Title = title + " (refreshed)",
                Items = items
            });
            check(_window.ShortcutSections[0].Width == 400 && _window.ShortcutSections[0].Height == 300,
                "Refreshing a section preserves dimensions independently of its display title");
            _window.Width = 800;
            await Task.Delay(100);
            var outer = _window.FindControl<ScrollViewer>("Shortcuts");
            check(outer.Extent.Width <= outer.Viewport.Width + 1,
                "Resized dashboard boxes still wrap without horizontal page overflow");
            using (var screenshot = CaptureDesktopWindow())
                screenshot.Save(Path.Combine(directory, "dashboard-resized.png"));
            option.PersistentValue = "{invalid json";
            check(DashboardLayoutStore.Load().Height == DashboardLayout.DefaultHeight,
                "Malformed saved layout falls back to usable dashboard defaults");
        }
        finally
        {
            option.PersistentValue = original;
            FlowBloxOptions.GetOptionInstance().Save(throwOnError: true);
        }
    }
}
