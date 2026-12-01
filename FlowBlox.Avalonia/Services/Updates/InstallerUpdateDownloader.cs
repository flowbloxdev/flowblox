using System;
using System.Diagnostics;
using System.IO;

namespace FlowBlox.AvaloniaDesktop.Services.Updates;

internal static class InstallerUpdateDownloader
{
    internal static ProcessStartInfo CreateStartInfo(InstallerUpdateInfo update, string updateDirectory)
    {
        var executable = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FlowBlox.CLI.exe" : "FlowBlox.CLI");
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        startInfo.ArgumentList.Add("download-update");
        startInfo.ArgumentList.Add("--installer-url");
        startInfo.ArgumentList.Add(update.InstallerUrl);
        startInfo.ArgumentList.Add("--directory");
        startInfo.ArgumentList.Add(updateDirectory);
        startInfo.ArgumentList.Add("--target-version");
        startInfo.ArgumentList.Add(update.Version.ToString());
        return startInfo;
    }
}
