using System.Windows;
using FlowBlox.UICore.PopUp.Views;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Retains the old synchronous entry points for the WPF compatibility views.
/// </summary>
public static class WpfComponentPopupExtensions
{
    public static Window CreateQuickStartWindow(this IComponentPopupProvider provider)
    {
        var content = provider.CreateQuickStartContent();
        return content == null ? null : new ComponentPopupWindow(content.Title, content.Items);
    }

    public static bool Show(this IComponentPopupProvider provider, object target, Window owner = null, bool force = false)
    {
        var content = provider.CreateContent(target, force);
        if (content == null)
            return false;

        owner ??= Application.Current?.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive);
        var dialog = new ComponentPopupWindow(content.Title, content.Items)
        {
            Owner = owner,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
        };
        if (dialog.ShowDialog() == true)
            content.Complete();
        return true;
    }
}
