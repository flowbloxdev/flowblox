using System;
using System.Windows.Threading;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private void ShowProjectPanelSearch()
    {
        var panel = ProjectPanelWpfControl;
        if (panel == null)
            return;
        ActivatePanel(_dockContentProjectPanel);
        panel.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(panel.ShowSearch));
    }
}
