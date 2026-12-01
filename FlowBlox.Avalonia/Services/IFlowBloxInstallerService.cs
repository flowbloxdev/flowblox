using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Services.Updates;

namespace FlowBlox.AvaloniaDesktop.Services
{
    public interface IFlowBloxInstallerService
    {
        Task<InstallerUpdateInfo> GetLatestInstallerUpdateAsync(string manifestUrl);

        Task<string> GetDownloadedInstallerAsync(InstallerUpdateInfo update, string updateDownloadDirectoryName);

        Task<string> DownloadInstallerAsync(InstallerUpdateInfo update, string updateDownloadDirectoryName);
    }
}
