using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using FlowBlox.Core.Attributes;
using FlowBlox.UICore.Resolver;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckComboBoxStatusAsync(Action<bool, string> check)
    {
        var target = new ComboBoxStatusFixture();
        var window = new Window { Width = 400, Height = 140, ShowInTaskbar = false };
        var resolver = new PropertyControlResolver(window);
        var editor = resolver.Resolve(
            target.GetType().GetProperty(nameof(target.Selected)),
            target, false, null, new PropertyControlBindingContext(target)).Control;
        window.Content = editor;
        try
        {
            window.Show();
            await Task.Delay(50);
            window.UpdateLayout();
            var selector = FindFieldSelectionVisual<SelectionDropDownControl>(editor);
            var icon = FindFieldSelectionVisual<Image>(selector);
            check(icon.Visibility == Visibility.Collapsed && Equals(selector.ToolTip, "Default: Warning"),
                "The dropdown exposes its default without an override icon");

            selector.SetCurrentValue(SelectionDropDownControl.SelectedValueProperty, NotificationType.Error);
            check(icon.Visibility == Visibility.Visible && icon.Source != null
                && Equals(icon.ToolTip, selector.ToolTip) && target.Selected == NotificationType.Error,
                "Selecting a different value shows the shared status icon and tooltip");

            // The fixture only raises PropertyChanged for Standard, not for the computed Status.
            target.Standard = NotificationType.Error;
            check(ReferenceEquals(selector, FindFieldSelectionVisual<SelectionDropDownControl>(editor))
                && Equals(selector.SelectedValue, NotificationType.Error)
                && icon.Visibility == Visibility.Collapsed && Equals(selector.ToolTip, "Default: Error"),
                "A DependsOnProperty change refreshes the status without replacing the editor");
        }
        finally
        {
            window.Close();
        }
    }
}
