using FlowBlox.Core.Util.Updates;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Services.Updates;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private static async Task CheckInstallerUpdatesAsync(Action<bool, string> check, string directory)
    {
        var cacheDirectory = Path.Combine(directory, "update cache ' $literal", Guid.NewGuid().ToString("N"));
        using var server = new InstallerDownloadServer();
        var updater = new FlowBloxInstallerService();
        var update = new InstallerUpdateInfo(new Version(20, 1, 0), server.InstallerUrl);
        check(await updater.GetDownloadedInstallerAsync(update, cacheDirectory) == null,
            "An update without a completed download is offered for download");

        var installerPath = await updater.DownloadInstallerAsync(update, cacheDirectory);
        check(installerPath != null && File.Exists(installerPath), "A completed download is stored before becoming installable");
        var reopenedUpdater = new FlowBloxInstallerService();
        check(await reopenedUpdater.GetDownloadedInstallerAsync(update, cacheDirectory) == installerPath,
            "A new updater instance restores the completed package for the latest version");
        var newerUpdate = new InstallerUpdateInfo(new Version(20, 2, 0), update.InstallerUrl);
        check(await reopenedUpdater.GetDownloadedInstallerAsync(newerUpdate, cacheDirectory) == null,
            "A newer manifest version requires a fresh download even when the asset URL is unchanged");

        await File.WriteAllBytesAsync(installerPath, [1]);
        check(await reopenedUpdater.GetDownloadedInstallerAsync(update, cacheDirectory) == null,
            "An incomplete cached installer is not offered for installation");
        server.ReturnEmpty = true;
        check(await updater.DownloadInstallerAsync(newerUpdate, cacheDirectory) == null
                && await reopenedUpdater.GetDownloadedInstallerAsync(newerUpdate, cacheDirectory) == null,
            "An empty download never becomes a pending update");

        check(File.Exists(installerPath), "A failed replacement download preserves the previous package");
        var oldLogPath = Path.ChangeExtension(installerPath, ".install.log");
        await File.WriteAllTextAsync(oldLogPath, "Synthetic installer log");
        var legacyInstallerPath = Path.Combine(cacheDirectory, "Legacy.msi");
        await File.WriteAllBytesAsync(legacyInstallerPath, [1]);
        server.ReturnEmpty = false;
        var newerInstallerPath = await updater.DownloadInstallerAsync(newerUpdate, cacheDirectory);
        check(newerInstallerPath != null
                && await reopenedUpdater.GetDownloadedInstallerAsync(newerUpdate, cacheDirectory) == newerInstallerPath
                && !Directory.Exists(Path.GetDirectoryName(installerPath)) && !File.Exists(legacyInstallerPath),
            "A successful newer download removes old version directories, their logs and legacy MSI downloads");

        await CheckDetachedDownloadAsync(check, directory, server);

        await CheckCooperativeUpdateShutdownAsync(check, directory);
    }

    private static async Task CheckDetachedDownloadAsync(Action<bool, string> check, string directory, InstallerDownloadServer server)
    {
        server.HoldDownload = true;
        server.ResetDownload();
        var update = new InstallerUpdateInfo(new Version(20, 3, 0), server.InstallerUrl);
        var cacheDirectory = Path.Combine(directory, "detached update cache", Guid.NewGuid().ToString("N"));
        var parentStart = new ProcessStartInfo(Environment.ProcessPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        parentStart.ArgumentList.Add("--start-update-download");
        parentStart.ArgumentList.Add(update.Version.ToString());
        parentStart.ArgumentList.Add(update.InstallerUrl);
        parentStart.ArgumentList.Add(cacheDirectory);
        using var parent = Process.Start(parentStart);
        try
        {
            await server.DownloadRequested.Task.WaitAsync(TimeSpan.FromSeconds(30));
            parent.Kill(entireProcessTree: false);
            await parent.WaitForExitAsync();
            check(InstallerUpdateDownloadService.IsDownloadRunning(cacheDirectory),
                "The downloader remains active after the originating application process is terminated");
            var updater = new FlowBloxInstallerService();
            var requestCount = server.DownloadCount;
            var observedDownload = updater.DownloadInstallerAsync(update, cacheDirectory);
            await Task.Delay(1500);
            server.ReleaseDownload();
            var installerPath = await observedDownload.WaitAsync(TimeSpan.FromSeconds(30));
            check(installerPath != null && File.Exists(installerPath) && server.DownloadCount == requestCount,
                "A reopened application observes the detached download without transferring the package again");
        }
        finally
        {
            server.ReleaseDownload();
            server.HoldDownload = false;
            if (!parent.HasExited)
            {
                parent.Kill(entireProcessTree: false);
                await parent.WaitForExitAsync();
            }
        }
    }
}
