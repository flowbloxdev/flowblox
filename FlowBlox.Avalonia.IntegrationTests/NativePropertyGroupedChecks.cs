using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using NativeProperties = FlowBlox.UICore.Avalonia.Views.PropertyView;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativePropertyGroupsAsync(Action<bool, string> check)
    {
        var target = new NativePropertyGroupedSettings();
        target.OnAfterLoad();
        using var model = new PropertyViewModel();
        model.Open(target, deepCopy: false);
        var view = new NativeProperties { DataContext = model };
        var dialog = new Window { Width = 720, Height = 360, Content = view, ShowInTaskbar = false };
        try
        {
            dialog.Show(_window);
            await Task.Delay(100);
            var selector = FindNativePropertyEditor<EnumerationControlFactory>(view, nameof(target.Choice));
            var menu = (MenuFlyout)selector.Flyout;
            menu.ShowAt(selector);
            await WaitNativePropertyAsync(() => menu.IsOpen);
            var groups = menu.Items.OfType<MenuItem>().Where(item => item.Items.Count > 0).ToArray();
            check(groups.Length == 2 && groups[0].Items.OfType<MenuItem>().First().IsChecked && !model.IsDirty,
                "Grouped enum metadata opens native submenus with the configured typed choice checked and no initial write");
            groups[1].Items.OfType<MenuItem>().Single().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            check(target.Choice == NativePropertyGroupedChoice.Gamma && model.IsDirty && !menu.IsOpen,
                "Choosing a native enum submenu item commits its enum value and closes the dropdown");
            menu.Items.OfType<MenuItem>().Single(item => item.Items.Count == 0).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            check(target.Choice == null, "The native grouped enum's empty entry preserves nullable semantics");
        }
        finally
        {
            dialog.Close();
        }
    }
}
