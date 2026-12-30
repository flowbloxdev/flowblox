using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckContextMenusAsync(string directory, Action<bool, string> check)
    {
        _window.ActivatePanel(ProjectPanelView);
        await Task.Delay(100);
        var projectControl = ProjectPanelView.GraphControl;
        var node = projectControl.ViewModel.Nodes.First(item => !item.IsNote);
        projectControl.ViewModel.SelectNode(node, toggle: false, extend: false);
        projectControl.UpdateLayout();
        var graph = global::Avalonia.Controls.ControlExtensions.FindControl<FlowBlox.UICore.Avalonia.Views.ProjectGraphCanvas>(projectControl, "GraphCanvas");
        var card = graph.Cards[node];
        var projectMenu = card.ContextMenu;
        try
        {
            projectMenu.Open(card);
            await Task.Delay(100);
            var entries = projectMenu.Items.OfType<global::Avalonia.Controls.MenuItem>().ToList();
            check(projectMenu.IsOpen && entries.Any(item => !item.IsEffectivelyEnabled),
                "Native project context menu opens and preserves disabled commands");
            SaveNativeControlImage(projectMenu, Path.Combine(directory, "project-context-menu.png"));
            var submenu = entries.First(item => item.ItemCount > 0 && item.IsEffectivelyEnabled);
            submenu.IsSubMenuOpen = true;
            await Task.Delay(75);
            check(submenu.IsSubMenuOpen, "Native project execution-index submenu opens");
            submenu.IsSubMenuOpen = false;
            var breakpoint = entries.Single(item => ReferenceEquals(item.Command, projectControl.ViewModel.ToggleBreakpointCommand));
            var previous = node.InternalFlowBlock.BreakPoint;
            breakpoint.Command.Execute(null);
            check(node.InternalFlowBlock.BreakPoint != previous, "Native project context command toggles the original breakpoint");
            breakpoint.Command.Execute(null);
        }
        finally
        {
            projectMenu.Close();
        }

        _window.ActivatePanel(ManagedObjectsPanel);
        _window.UpdateLayout();
        await Task.Delay(250);
        var managedView = (FlowBlox.UICore.Avalonia.Views.ManagedObjectsViewControl)ManagedObjectsPanel.Content;
        var managedList = global::Avalonia.Controls.ControlExtensions.FindControl<global::Avalonia.Controls.DataGrid>(managedView, "ManagedObjectsListView");
        try
        {
            managedList.ContextMenu.Open(managedList);
            await Task.Delay(100);
            check(managedList.ContextMenu.IsOpen &&
                  ReferenceEquals(((global::Avalonia.Controls.MenuItem)managedList.ContextMenu.Items[0]).Command,
                      managedView.ViewModel.AddCommand),
                "Native managed-object context menu opens and binds its shared actions");
            SaveNativeControlImage(managedList.ContextMenu, System.IO.Path.Combine(directory, "managed-objects-context-menu.png"));
        }
        finally
        {
            managedList.ContextMenu.Close();
        }

        var nativeFieldView = await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.FieldViewControl>(FieldPanel);
        var fieldList = global::Avalonia.Controls.ControlExtensions.FindControl<global::Avalonia.Controls.DataGrid>(nativeFieldView, "FieldListView");
        if (nativeFieldView.ViewModel.Fields.Count > 0)
            fieldList.SelectedIndex = 0;
        try
        {
            fieldList.ContextMenu.Open(fieldList);
            await WaitNativePropertyAsync(() => fieldList.ContextMenu.IsOpen &&
                fieldList.ContextMenu.Items[0] is global::Avalonia.Controls.MenuItem menuItem &&
                ReferenceEquals(menuItem.Command, nativeFieldView.ViewModel.OpenFieldValueCommand));
            check(fieldList.ContextMenu.IsOpen &&
                  ReferenceEquals(((global::Avalonia.Controls.MenuItem)fieldList.ContextMenu.Items[0]).Command,
                      nativeFieldView.ViewModel.OpenFieldValueCommand),
                "Native field context menu opens and binds its selection action");
            SaveNativeControlImage(fieldList.ContextMenu, System.IO.Path.Combine(directory, "field-context-menu.png"));
        }
        finally
        {
            fieldList.ContextMenu.Close();
        }

    }

    private static void SaveMenuImage(string directory, FrameworkElement element, string fileName)
    {
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth),
            (int)Math.Ceiling(element.ActualHeight),
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(directory, fileName));
        encoder.Save(stream);
    }

    private static IEnumerable<T> MenuVisuals<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
                yield return match;
            foreach (var descendant in MenuVisuals<T>(child))
                yield return descendant;
        }
    }
}
