using System.Diagnostics;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Opens desktop locations without applying Windows executable names to other operating systems.
/// Linux file managers are opened at the containing directory when portable file selection is unavailable.
/// </summary>
public static class DesktopFileSystem
{
    public static void OpenDirectory(string directory)
    {
        var executable = OperatingSystem.IsWindows() ? "explorer.exe" : OperatingSystem.IsMacOS() ? "open" : "xdg-open";
        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        start.ArgumentList.Add(directory);
        Process.Start(start);
    }

    public static void RevealFile(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            start.ArgumentList.Add($"/select,{path}");
            Process.Start(start);
        }
        else if (OperatingSystem.IsMacOS())
        {
            var start = new ProcessStartInfo("open") { UseShellExecute = false };
            start.ArgumentList.Add("-R");
            start.ArgumentList.Add(path);
            Process.Start(start);
        }
        else
        {
            OpenDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        }
    }
}
