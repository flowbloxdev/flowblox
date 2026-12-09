using System.Diagnostics;

namespace FlowBlox.Core.Util;

/// <summary>
/// Opens configuration in the existing local WebServer without starting another host.
/// </summary>
public static class WebServerNavigation
{
    public static void Open(string path)
    {
        using var process = WebServerProcess.GetActiveProcess();
        if (process == null)
            throw new InvalidOperationException("The WebServer is not running.");
        if (!path.StartsWith('/') || path.StartsWith("//") || path.Contains('\\'))
            throw new ArgumentException("Only local application paths are supported.", nameof(path));
        var configuration = WebServerConfigurationStore.Load();
        var address = configuration.BindAddress is "0.0.0.0" or "::" ? "localhost" : configuration.BindAddress;
        var builder = new UriBuilder(
            string.IsNullOrEmpty(configuration.CertificateFile) ? "http" : "https",
            address,
            configuration.Port,
            path);
        Process.Start(new ProcessStartInfo(builder.Uri.AbsoluteUri) { UseShellExecute = true });
    }
}