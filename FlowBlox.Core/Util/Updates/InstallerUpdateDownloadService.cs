using System.Text.Json;
using FlowBlox.Core.Logging;

namespace FlowBlox.Core.Util.Updates;

public static class InstallerUpdateDownloadService
{
    public const int AlreadyRunningExitCode = 3;

    public static async Task<int> DownloadAsync(
        string installerUrl,
        Version version,
        string directory,
        CancellationToken cancellationToken = default)
    {
        if (!Services.ApplicationStateService.Current.SupportsInstallerUpdates)
            throw new InvalidOperationException("Installer updates are unavailable in the portable package.");

        cancellationToken.ThrowIfCancellationRequested();
        directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        Directory.CreateDirectory(directory);
        FileStream downloadLock;
        try
        {
            downloadLock = OpenDownloadLock(directory);
        }
        catch (IOException exception) when (IsSharingViolation(exception))
        {
            return AlreadyRunningExitCode;
        }

        using (downloadLock)
        {
            string? partialPath = null;
            string? metadataPartialPath = null;
            try
            {
                var cached = await ReadMetadataAsync(directory);
                if (cached != null && Version.TryParse(cached.Version, out var cachedVersion) && cachedVersion > version)
                    return 0;
                if (GetCachedInstallerPath(cached, version, directory) != null)
                    return 0;

                var uri = new Uri(installerUrl, UriKind.Absolute);
                var fileName = Path.GetFileName(uri.LocalPath);
                if (uri.Scheme is not ("http" or "https")
                    || !string.Equals(Path.GetExtension(fileName), ".msi", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("The update URL must reference an HTTP or HTTPS MSI package.");

                var versionDirectory = Path.Combine(directory, version.ToString());
                Directory.CreateDirectory(versionDirectory);
                var targetPath = Path.Combine(versionDirectory, fileName);
                partialPath = targetPath + ".partial";
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromMinutes(30));
                using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
                using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                response.EnsureSuccessStatusCode();
                long length;
                await using (var input = await response.Content.ReadAsStreamAsync(timeout.Token))
                await using (var output = File.Create(partialPath))
                {
                    await input.CopyToAsync(output, timeout.Token);
                    length = output.Length;
                }
                if (length == 0 || response.Content.Headers.ContentLength.HasValue
                    && length != response.Content.Headers.ContentLength.Value)
                    throw new IOException("The update installer download is empty or incomplete.");

                File.Move(partialPath, targetPath, true);
                var metadata = new DownloadedInstallerUpdate
                {
                    Version = version.ToString(),
                    FileName = fileName,
                    Length = length
                };
                var metadataPath = Path.Combine(directory, "downloaded-update.json");
                metadataPartialPath = metadataPath + ".partial";
                await File.WriteAllTextAsync(metadataPartialPath, JsonSerializer.Serialize(metadata));
                File.Move(metadataPartialPath, metadataPath, true);
                WriteDownloadLog(directory, "Completed update download: " + version);
                CleanupOldDownloads(directory, version);
                return 0;
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Installer update download failed.", exception);
                WriteDownloadLog(directory, "Update download failed: " + exception);
                return 1;
            }
            finally
            {
                DeletePartial(partialPath);
                DeletePartial(metadataPartialPath);
            }
        }
    }

    public static async Task<string?> GetDownloadedInstallerAsync(Version version, string directory)
    {
        return GetCachedInstallerPath(await ReadMetadataAsync(directory), version, directory);
    }

    public static bool IsDownloadRunning(string directory)
    {
        try
        {
            using var downloadLock = OpenDownloadLock(directory);
            return false;
        }
        catch (IOException exception) when (IsSharingViolation(exception))
        {
            return true;
        }
    }

    private static FileStream OpenDownloadLock(string directory) => File.Open(
        Path.Combine(directory, "download.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

    private static bool IsSharingViolation(IOException exception) => (exception.HResult & 0xFFFF) is 32 or 33 or 11;

    private static async Task<DownloadedInstallerUpdate?> ReadMetadataAsync(string directory)
    {
        var metadataPath = Path.Combine(directory, "downloaded-update.json");
        if (!File.Exists(metadataPath))
            return null;

        try
        {
            return JsonSerializer.Deserialize<DownloadedInstallerUpdate>(await File.ReadAllTextAsync(metadataPath));
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to read downloaded update metadata.", exception);
            return null;
        }
    }

    private static string? GetCachedInstallerPath(DownloadedInstallerUpdate? metadata, Version version, string directory)
    {
        if (metadata == null || !Version.TryParse(metadata.Version, out var cachedVersion) || cachedVersion != version
            || string.IsNullOrWhiteSpace(metadata.FileName) || Path.GetFileName(metadata.FileName) != metadata.FileName
            || !string.Equals(Path.GetExtension(metadata.FileName), ".msi", StringComparison.OrdinalIgnoreCase))
            return null;

        var installerPath = Path.Combine(directory, version.ToString(), metadata.FileName);
        var installer = new FileInfo(installerPath);
        return installer.Exists && metadata.Length > 0 && installer.Length == metadata.Length ? installerPath : null;
    }

    private static void CleanupOldDownloads(string directory, Version version)
    {
        try
        {
            foreach (var oldDirectory in Directory.EnumerateDirectories(directory))
            {
                if (!Version.TryParse(Path.GetFileName(oldDirectory), out var oldVersion) || oldVersion == version
                    || (File.GetAttributes(oldDirectory) & FileAttributes.ReparsePoint) != 0)
                    continue;
                if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(oldDirectory)), directory,
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    throw new IOException("An update cleanup directory is outside the cache.");

                foreach (var file in Directory.EnumerateFiles(oldDirectory))
                {
                    if (file.EndsWith(".msi", StringComparison.OrdinalIgnoreCase)
                        || file.EndsWith(".msi.partial", StringComparison.OrdinalIgnoreCase)
                        || file.EndsWith(".msi.previous", StringComparison.OrdinalIgnoreCase)
                        || file.EndsWith(".install.log", StringComparison.OrdinalIgnoreCase))
                        File.Delete(file);
                }
                if (!Directory.EnumerateFileSystemEntries(oldDirectory).Any())
                    Directory.Delete(oldDirectory);
            }
            foreach (var file in Directory.EnumerateFiles(directory, "*.msi"))
                File.Delete(file);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to clean up older update downloads.", exception);
            WriteDownloadLog(directory, "Failed to clean up older update downloads: " + exception);
        }
    }

    private static void DeletePartial(string? path)
    {
        if (path == null)
            return;
        try
        {
            File.Delete(path);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to remove partial update download: " + path, exception);
        }
    }

    private static void WriteDownloadLog(string directory, string message)
    {
        try
        {
            File.AppendAllText(Path.Combine(directory, "download.log"), message + Environment.NewLine);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to write the update download log.", exception);
        }
    }
}
