using System.Diagnostics;
using FlowBlox.Core.Logging;

namespace FlowBlox.UICore.Utilities;

internal static class MarkdownNavigation
{
    internal static void OpenLink(object? parameter)
    {
        if (!Uri.TryCreate(parameter?.ToString(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return;

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to open a Markdown hyperlink.", exception);
        }
    }
}
