using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Runtime.Versioning;

namespace FlowBlox.Core.Util.Updates;

[SupportedOSPlatform("windows")]
public sealed class UpdateShutdownService : IUpdateShutdownService
{
    private readonly string _installationDirectory;
    private readonly int _excludedProcessId;

    public UpdateShutdownService(string installationDirectory, int excludedProcessId)
    {
        _installationDirectory = Path.TrimEndingDirectorySeparator(IOUtil.GetFullPath(installationDirectory))
            + Path.DirectorySeparatorChar;
        _excludedProcessId = excludedProcessId;
    }

    public IReadOnlyList<UpdateShutdownTarget> GetTargets()
    {
        var targets = new List<UpdateShutdownTarget>();
        using var serviceQuery = new ManagementObjectSearcher("SELECT Name, DisplayName, ProcessId, PathName FROM Win32_Service WHERE State <> 'Stopped'");
        using var services = serviceQuery.Get();
        foreach (ManagementObject service in services)
        {
            using (service)
            {
                var commandLine = service["PathName"] as string;
                if (!IsInstallationCommand(commandLine, _installationDirectory))
                    continue;

                targets.Add(new UpdateShutdownTarget
                {
                    ProcessId = Convert.ToInt32(service["ProcessId"]),
                    Name = service["DisplayName"] as string,
                    ServiceName = service["Name"] as string
                });
            }
        }

        var serviceProcesses = targets.Select(target => target.ProcessId).ToHashSet();
        using var processQuery = new ManagementObjectSearcher("SELECT ProcessId, Name, ExecutablePath, CommandLine FROM Win32_Process");
        using var processes = processQuery.Get();
        foreach (ManagementObject process in processes)
        {
            using (process)
            {
                var processId = Convert.ToInt32(process["ProcessId"]);
                if (processId == Environment.ProcessId || processId == _excludedProcessId || serviceProcesses.Contains(processId))
                    continue;

                var executablePath = process["ExecutablePath"] as string;
                var processName = process["Name"] as string;
                if (string.IsNullOrWhiteSpace(executablePath)
                    && processName?.StartsWith("FlowBlox", StringComparison.OrdinalIgnoreCase) == true)
                    throw new UnauthorizedAccessException("Unable to verify the installation path of process " + processName + " (PID " + processId + ").");

                if (!IsInstallationProcess(executablePath, process["CommandLine"] as string, _installationDirectory))
                    continue;

                using var activeProcess = OpenProcess(processId);
                if (activeProcess == null)
                    continue;

                targets.Add(new UpdateShutdownTarget
                {
                    ProcessId = processId,
                    StartedUtc = activeProcess.StartTime.ToUniversalTime(),
                    Name = process["Name"] as string
                });
            }
        }

        return targets.OrderBy(target => string.IsNullOrWhiteSpace(target.ServiceName))
            .ThenBy(target => target.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task StopAsync(IReadOnlyList<UpdateShutdownTarget> targets)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var administrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        if (targets.Any(target => !string.IsNullOrWhiteSpace(target.ServiceName)) && !administrator)
        {
            var executable = Path.Combine(_installationDirectory, "FlowBlox.CLI.exe");
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = _installationDirectory,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            startInfo.ArgumentList.Add("prepare-update");
            startInfo.ArgumentList.Add("--installation-directory");
            startInfo.ArgumentList.Add(_installationDirectory);
            startInfo.ArgumentList.Add("--parent-process-id");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var elevated = Process.Start(startInfo);
            if (elevated == null)
                throw new InvalidOperationException("The elevated FlowBlox shutdown command could not be started.");

            await elevated.WaitForExitAsync();
            if (elevated.ExitCode != 0)
                throw new InvalidOperationException("The elevated FlowBlox shutdown command failed.");
        }
        else
        {
            foreach (var target in targets.Where(target => !string.IsNullOrWhiteSpace(target.ServiceName)))
                await StopServiceAsync(target.ServiceName);

            // Stop accepting new work before asking CLI and runner processes to finish.
            foreach (var target in targets.Where(target => string.IsNullOrWhiteSpace(target.ServiceName))
                .OrderBy(target => target.Name?.Contains("WebServer", StringComparison.OrdinalIgnoreCase) == true ? 0 : 1))
                await StopProcessAsync(target);
        }

        var remaining = GetTargets();
        if (remaining.Count > 0)
            throw new InvalidOperationException("FlowBlox processes or services are still running: "
                + string.Join("; ", remaining.Select(target => target.DisplayName)));
    }

    public static bool IsInstallationProcess(string? executablePath, string? commandLine, string installationDirectory)
    {
        var root = Path.TrimEndingDirectorySeparator(IOUtil.GetFullPath(installationDirectory)) + Path.DirectorySeparatorChar;
        if (!string.IsNullOrWhiteSpace(executablePath) && executablePath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return true;

        if (!string.Equals(Path.GetFileName(executablePath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            return false;

        return ContainsInstallationAssembly(commandLine, root);
    }

    public static bool IsInstallationCommand(string? commandLine, string installationDirectory)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
            return false;

        var executable = Regex.Match(commandLine, "^\\s*(?:\"(?<path>[^\"]+)\"|(?<path>.+?\\.exe)(?:\\s|$))", RegexOptions.IgnoreCase);
        return executable.Success && IsInstallationProcess(executable.Groups["path"].Value, commandLine, installationDirectory);
    }

    private static bool ContainsInstallationAssembly(string? commandLine, string installationDirectory)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
            return false;

        var pattern = "(?:^|[\\s\"])" + Regex.Escape(installationDirectory)
            + "(?:WebServer[\\\\/])?FlowBlox(?:\\.(?:CLI|RunnerHost|WorkerService|WebServer))?\\.dll(?:[\\s\"]|$)";
        return Regex.IsMatch(commandLine, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static async Task StopServiceAsync(string serviceName)
    {
        var escapedName = serviceName.Replace("\\", "\\\\").Replace("\"", "\\\"");
        using var service = new ManagementObject("Win32_Service.Name=\"" + escapedName + "\"");
        service.Get();
        if (string.Equals(service["State"] as string, "Stopped", StringComparison.OrdinalIgnoreCase))
            return;

        var result = Convert.ToUInt32(service.InvokeMethod("StopService", null));
        if (result != 0 && result != 6)
            throw new InvalidOperationException("Unable to stop Windows service " + serviceName + "; result " + result + ".");

        for (var attempt = 0; attempt < 240; attempt++)
        {
            service.Get();
            if (string.Equals(service["State"] as string, "Stopped", StringComparison.OrdinalIgnoreCase))
                return;
            await Task.Delay(250);
        }
        throw new TimeoutException("Windows service did not stop: " + serviceName);
    }

    private static async Task StopProcessAsync(UpdateShutdownTarget target)
    {
        using var process = OpenProcess(target.ProcessId);
        if (process == null || target.StartedUtc != process.StartTime.ToUniversalTime())
            return;

        try
        {
            await ApplicationShutdownListener.RequestAsync(process.Id);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
            if (process.HasExited)
                return;
            if (!process.CloseMainWindow())
                throw new InvalidOperationException("Process does not support cooperative shutdown: " + target.DisplayName, ex);
        }

        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
    }

    private static Process? OpenProcess(int processId)
    {
        try
        {
            var process = Process.GetProcessById(processId);
            if (!process.HasExited)
                return process;
            process.Dispose();
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
