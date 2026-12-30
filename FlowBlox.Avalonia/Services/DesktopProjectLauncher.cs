using System;
using System.Diagnostics;
using System.IO;

namespace FlowBlox.AvaloniaDesktop.Services;

internal static class DesktopProjectLauncher
{
    public static void Open(string projectFile) => Start($"--project={projectFile}");

    public static void Restart(string argument)
    {
        Start(argument);
        Environment.Exit(0);
    }

    private static void Start(string argument)
    {
        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
            throw new InvalidOperationException("The desktop executable path is unavailable.");

        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        if (string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(DesktopProjectLauncher).Assembly.Location);
        start.ArgumentList.Add(argument);
        Process.Start(start);
    }
}
