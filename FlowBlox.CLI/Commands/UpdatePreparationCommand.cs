using FlowBlox.Core.Util.Updates;
using System;
using System.Threading.Tasks;
using FlowBlox.CLI.Options;
using FlowBlox.Core.Logging;

namespace FlowBlox.CLI.Commands;

internal static class UpdatePreparationCommand
{
    public static async Task<int> RunAsync(PrepareUpdateOptions options)
    {
        try
        {
            var service = new UpdateShutdownService(options.InstallationDirectory, options.ParentProcessId);
            await service.StopAsync(service.GetTargets());
            return 0;
        }
        catch (Exception ex)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to prepare the installation for an update.", ex);
            return 1;
        }
    }
}
