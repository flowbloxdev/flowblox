using System;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.Services.Updates;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed class InstallerUpdateScenarioService : IFlowBloxInstallerService
{
    private TaskCompletionSource<string> _download;
    private Version _cachedVersion;
    private string _cachedPath;

    public InstallerUpdateInfo LatestUpdate { get; private set; }

    public int DownloadCount { get; private set; }

    public TaskCompletionSource DownloadStarted { get; private set; }

    public void Prepare(Version version)
    {
        LatestUpdate = new InstallerUpdateInfo(version, "https://example.invalid/FlowBlox.msi");
        DownloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _download = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void CompleteDownload(string path)
    {
        _download.SetResult(path);
    }

    public Task<InstallerUpdateInfo> GetLatestInstallerUpdateAsync(string manifestUrl)
    {
        return Task.FromResult(LatestUpdate);
    }

    public Task<string> GetDownloadedInstallerAsync(InstallerUpdateInfo update, string updateDownloadDirectoryName)
    {
        return Task.FromResult(update.Version == _cachedVersion ? _cachedPath : null);
    }

    public async Task<string> DownloadInstallerAsync(InstallerUpdateInfo update, string updateDownloadDirectoryName)
    {
        DownloadCount++;
        DownloadStarted.SetResult();
        var path = await _download.Task;
        if (path != null)
        {
            _cachedVersion = update.Version;
            _cachedPath = path;
        }
        return path;
    }
}
