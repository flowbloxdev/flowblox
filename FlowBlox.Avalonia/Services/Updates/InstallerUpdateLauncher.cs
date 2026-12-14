using FlowBlox.Core.Util.Updates;
using System;
using System.Diagnostics;
using System.IO;
using FlowBlox.Core.Logging;

namespace FlowBlox.AvaloniaDesktop.Services.Updates
{
    internal static class InstallerUpdateLauncher
    {
        private static string _pendingInstallerPath;

        public static void Schedule(string installerPath)
        {
            if (!Core.Services.ApplicationStateService.Current.SupportsInstallerUpdates)
                throw new InvalidOperationException("Installer updates are unavailable in the portable package.");

            if (!File.Exists(installerPath) ||
                !string.Equals(Path.GetExtension(installerPath), ".msi", StringComparison.OrdinalIgnoreCase))
                throw new FileNotFoundException("The downloaded MSI update is unavailable.", installerPath);

            _pendingInstallerPath = installerPath;
        }

        public static void LaunchPending()
        {
            var installerPath = _pendingInstallerPath;
            _pendingInstallerPath = null;
            if (string.IsNullOrWhiteSpace(installerPath))
                return;

            try
            {
                var shutdown = new UpdateShutdownService(AppContext.BaseDirectory, Environment.ProcessId);
                if (shutdown.GetTargets().Count > 0)
                    throw new InvalidOperationException("Update installation was skipped because other FlowBlox processes or services are running.");

                using var process = Process.Start(CreateStartInfo(installerPath, Path.ChangeExtension(installerPath, ".install.log")));
                if (process == null)
                    throw new InvalidOperationException("Windows Installer could not be started.");
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Failed to start the pending MSI update.", ex);
            }
        }

        internal static ProcessStartInfo CreateStartInfo(string installerPath, string logPath)
        {
            return new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe"),
                Arguments = "/i \"" + installerPath + "\" /quiet /norestart /L*v \"" + logPath + "\"",
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System),
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
        }
    }
}