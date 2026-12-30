using System.Windows;
using FlowBlox.UICore.PopUp.Views;
using FlowBlox.UICore.PopUp.Provider;

namespace FlowBlox.UICore.PopUp.Implementations;

public static class IterationContextQuickStart
{
    public static IReadOnlyList<ComponentPopupItem> CreateItems() => IterationContextQuickStartContent.CreateItems();

    public static void Show(Window? owner)
    {
        var content = IterationContextQuickStartContent.CreateContent();
        var window = new ComponentPopupWindow(content.Title, content.Items)
        {
            Owner = owner,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
        };
        window.ShowDialog();
    }
}
