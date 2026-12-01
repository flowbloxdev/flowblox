using FlowBlox.Core.Util.Updates;
using FlowBlox.Core.Logging;
using FlowBlox.AvaloniaDesktop.Services;
using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace FlowBlox.AvaloniaDesktop.Services.Updates
{
    public class FlowBloxInstallerService : IFlowBloxInstallerService
    {
        private readonly HttpClient _httpClient;

        public FlowBloxInstallerService()
            : this(new HttpClient())
        {
        }

        internal FlowBloxInstallerService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<InstallerUpdateInfo> GetLatestInstallerUpdateAsync(string manifestUrl)
        {
            if (string.IsNullOrWhiteSpace(manifestUrl))
                return null;

            try
            {
                var xml = await _httpClient.GetStringAsync(manifestUrl);
                var doc = XDocument.Parse(xml);

                var root = doc.Root;
                if (root == null || !string.Equals(root.Name.LocalName, "FlowBloxInstallerUpdate", StringComparison.OrdinalIgnoreCase))
                    return null;

                var versionText = root.Element("LatestVersion")?.Value?.Trim();
                var installerUrl = root.Element("InstallerUrl")?.Value?.Trim();

                if (string.IsNullOrWhiteSpace(versionText) || string.IsNullOrWhiteSpace(installerUrl))
                    return null;

                if (!Version.TryParse(versionText, out var version))
                    return null;

                return new InstallerUpdateInfo(version, installerUrl);
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Failed to load installer update manifest.", ex);
                return null;
            }
        }

        public async Task<string> GetDownloadedInstallerAsync(InstallerUpdateInfo update, string updateDownloadDirectoryName)
        {
            if (update == null || string.IsNullOrWhiteSpace(updateDownloadDirectoryName))
                return null;

            try
            {
                var updateDirectory = GetUpdateDirectory(updateDownloadDirectoryName);
                return await InstallerUpdateDownloadService.GetDownloadedInstallerAsync(update.Version, updateDirectory);
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn("Failed to read downloaded update metadata.", ex);
                return null;
            }
        }

        public async Task<string> DownloadInstallerAsync(InstallerUpdateInfo update, string updateDownloadDirectoryName)
        {
            if (update == null || string.IsNullOrWhiteSpace(updateDownloadDirectoryName))
                return null;

            try
            {
                var updateDirectory = GetUpdateDirectory(updateDownloadDirectoryName);
                Directory.CreateDirectory(updateDirectory);
                while (true)
                {
                    var existingInstaller = await GetDownloadedInstallerAsync(update, updateDownloadDirectoryName);
                    if (existingInstaller != null)
                        return existingInstaller;

                    // This process owns the transfer and deliberately outlives the desktop application.
                    using var downloader = System.Diagnostics.Process.Start(InstallerUpdateDownloader.CreateStartInfo(update, updateDirectory));
                    if (downloader == null)
                        throw new InvalidOperationException("The update downloader could not be started.");

                    await downloader.WaitForExitAsync();
                    if (downloader.ExitCode == 0)
                        return await GetDownloadedInstallerAsync(update, updateDownloadDirectoryName);

                    if (downloader.ExitCode != InstallerUpdateDownloadService.AlreadyRunningExitCode)
                        throw new InvalidOperationException("The update downloader failed with exit code " + downloader.ExitCode
                            + ". See " + Path.Combine(updateDirectory, "download.log"));

                    // A previous app session already started a download. Observe its cache instead of duplicating it.
                    while (InstallerUpdateDownloadService.IsDownloadRunning(updateDirectory))
                    {
                        await Task.Delay(500);
                    }
                }
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Failed to download installer update.", ex);
                return null;
            }
        }

        private static string GetUpdateDirectory(string updateDownloadDirectoryName)
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FlowBlox",
                updateDownloadDirectoryName);
        }
    }
}
