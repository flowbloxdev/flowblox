using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using FlowBlox.UICore.ViewModels.ProjectPanel;
using FlowBlox.UICore.Views;
using FlowBlox.UICore.Views.ProjectPanel;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task VerifyProjectPanelSearchAsync(string directory, ProjectPanelWpfControl panel, List<string> checks)
    {
        var node = panel.ViewModel.Nodes.Single(node => node.Name == "Normal");
        var selectedBefore = panel.ViewModel.SelectedNodes.ToArray();
        node.X = 4200;
        node.Y = 2600;
        panel.ViewModel.EnsureCanvasContainsNode(node, 300, 300);
        for (var index = 0; index < 18; index++)
            node.Rows.Add(new FlowBlockRenderRowViewModel("property", "Visible", "filler " + index));
        var deepRow = new FlowBlockRenderRowViewModel("property", "Visible", "deep search target");
        node.Rows.Add(deepRow);
        node.NotifyRuntimeStateChanged();
        var editMenu = _window.Menus.Single(menu => menu.DropDownItems.Any(entry =>
            entry.Gesture?.Key == global::Avalonia.Input.Key.C
            && entry.Gesture.KeyModifiers == global::Avalonia.Input.KeyModifiers.Control));
        var findCommand = editMenu.DropDownItems.Single(entry =>
            entry.Gesture?.Key == global::Avalonia.Input.Key.F
            && entry.Gesture.KeyModifiers == global::Avalonia.Input.KeyModifiers.Control);
        findCommand.Execute(null);
        await Task.Delay(150);
        Require(panel.Search.IsOpen && ((TextBox)panel.FindName("SearchQuery")).IsKeyboardFocusWithin,
            "The Edit menu search command activates the ProjectPanel and focuses its query", checks);
        panel.Search.Query = "search target";
        await Task.Delay(150);
        panel.UpdateLayout();

        Require(panel.Search.ResultCount == 1 && ReferenceEquals(panel.Search.Current?.Row, deepRow),
            "Project search finds displayed values in rows beyond the node viewport", checks);
        var outer = (ScrollViewer)panel.FindName("CanvasScrollViewer");
        Require(outer.HorizontalOffset > 1000 && outer.VerticalOffset > 1000,
            "Search navigation scrolls to distant nodes", checks);
        var highlighted = MenuVisuals<SearchHighlightTextBlock>(panel).Single(block => Equals(block.DataContext, deepRow));
        Require(highlighted.Inlines.OfType<Run>().Any(run => run.Background != null),
            "Search highlights matching text inside the rendered row value", checks);
        var location = highlighted.TranslatePoint(new Point(), outer);
        Require(location.Y >= 0 && location.Y < outer.ViewportHeight,
            "A matched row is scrolled into the outer viewport", checks);
        var inner = MenuVisuals<ScrollViewer>(GetStyledNodeBorder(panel, node)).Single(view => view.Name == "FlowBlockContentScrollViewer");
        Require(inner.VerticalOffset > 0,
            "Search navigation also scrolls the node's inner content", checks);
        SaveMenuImage(directory, panel, "project-panel-search.png");
        panel.Search.Query = "not present anywhere";
        Require(panel.Search.ResultCount == 0 && !node.IsSearchResult && deepRow.SearchTerm.Length == 0,
            "A search without results clears previous highlights", checks);
        panel.Search.Query = "Product";
        Require(panel.Search.ResultCount == 7,
            "Search counts one target per displayed value row across nodes", checks);
        panel.Search.Close();
        Require(panel.ViewModel.SelectedNodes.SequenceEqual(selectedBefore) && !node.IsSearchResult,
            "Closing project search clears its highlights and preserves normal node selection", checks);
    }
}
