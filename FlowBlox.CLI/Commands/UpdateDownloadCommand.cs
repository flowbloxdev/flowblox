using FlowBlox.CLI.Options;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util.Updates;

namespace FlowBlox.CLI.Commands;

internal static class UpdateDownloadCommand
{
    public static async Task<int> RunAsync(DownloadUpdateOptions options, CancellationToken cancellationToken)
    {
        if (!Version.TryParse(options.Version, out var version))
        {
            Console.Error.WriteLine("--target-version must be a valid version number.");
            return 2;
        }

        try
        {
            return await InstallerUpdateDownloadService.DownloadAsync(options.InstallerUrl, version, options.Directory, cancellationToken);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to start the update download.", exception);
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}
