using FlowBlox.Core.Util.Updates;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Services.Updates;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private static async Task CheckCooperativeUpdateShutdownAsync(Action<bool, string> check, string directory)
    {
        const string installation = @"C:\Applications\FlowBlox";
        check(UpdateShutdownService.IsInstallationProcess(installation + @"\FlowBlox.CLI.exe", null, installation)
                && !UpdateShutdownService.IsInstallationProcess(installation + @"Other\FlowBlox.CLI.exe", null, installation),
            "Update shutdown discovery respects the installation directory boundary");
        check(UpdateShutdownService.IsInstallationCommand("\"" + installation + "\\FlowBlox.WorkerService.exe\" --config test.json", installation)
                && UpdateShutdownService.IsInstallationProcess(@"C:\Program Files\dotnet\dotnet.exe",
                    "dotnet.exe \"" + installation + "\\FlowBlox.RunnerHost.dll\" --request test.json", installation)
                && !UpdateShutdownService.IsInstallationCommand("C:\\Other\\service.exe --config \"" + installation + "\\test.json\"", installation),
            "Discovery includes FlowBlox services and dotnet-hosted runners without stopping unrelated services using a configuration path");

        var marker = Path.Combine(directory, "shutdown-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo(Environment.ProcessPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("--shutdown-test-process");
        start.ArgumentList.Add(marker);
        using var child = Process.Start(start);
        try
        {
            for (var attempt = 0; attempt < 120 && !File.Exists(marker); attempt++)
                await Task.Delay(100);

            check(File.Exists(marker), "The synthetic process registers its cooperative shutdown channel");
            var service = new UpdateShutdownService(AppContext.BaseDirectory, Environment.ProcessId);
            var target = service.GetTargets().Single(target => target.ProcessId == child.Id);
            await service.StopAsync([target]);
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            check(child.ExitCode == 0 && File.Exists(marker + ".stopped"),
                "Update preparation requests cooperative shutdown and waits for the process to exit without killing it");
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill(entireProcessTree: false);
                await child.WaitForExitAsync();
            }
        }
    }
}
