using System;
using System.Reflection;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.ViewModels;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckSpeechAvailabilityMenuAsync(Action<bool, string> check)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var windowType = _window.GetType();
        var entry = (MenuEntry)windowType.GetField("_speechConnect", flags).GetValue(_window);
        var tools = (MenuEntry)windowType.GetField("mnItmMisc", flags).GetValue(_window);
        var setAvailability = windowType.GetMethod("SetSpeechConnectAvailability", flags);

        check(!entry.Enabled && !tools.DropDownItems.Contains(entry),
            "Alexa connection is hidden and disabled before API availability is established");
        setAvailability.Invoke(_window, new object[] { true });
        check(entry.Enabled && tools.DropDownItems.Contains(entry),
            "A successful availability check exposes the Alexa connection menu");
        setAvailability.Invoke(_window, new object[] { false });
        check(!entry.Enabled && !tools.DropDownItems.Contains(entry),
            "Losing API availability removes the Alexa connection menu");

        var refresh = windowType.GetMethod("RefreshSpeechAvailabilityAsync", flags);
        var available = await (Task<bool>)refresh.Invoke(_window, new object[] { true });
        check(!available && !entry.Enabled && !tools.DropDownItems.Contains(entry),
            "A fresh click check without a running server safely keeps Alexa unavailable");
    }
}
