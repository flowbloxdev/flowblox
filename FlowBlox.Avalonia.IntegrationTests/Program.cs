using FlowBlox.Core.Util.Updates;
using System;
using System.IO;
using FlowBlox.AvaloniaDesktop.Hosting;

namespace FlowBlox.Avalonia.IntegrationTests;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--shutdown-test-process")
        {
            using var stop = new System.Threading.CancellationTokenSource();
            using var listener = new global::FlowBlox.Core.Util.Updates.ApplicationShutdownListener(() =>
            {
                File.WriteAllText(args[1] + ".stopped", "Cooperative shutdown accepted.");
                stop.Cancel();
            });
            File.WriteAllText(args[1], "Ready");
            return stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(60)) ? 0 : 1;
        }

        if (args.Length == 4 && args[0] == "--start-update-download")
        {
            var update = new global::FlowBlox.AvaloniaDesktop.Services.Updates.InstallerUpdateInfo(new Version(args[1]), args[2]);
            using var downloader = System.Diagnostics.Process.Start(
                global::FlowBlox.AvaloniaDesktop.Services.Updates.InstallerUpdateDownloader.CreateStartInfo(update, args[3]));
            System.Threading.Thread.Sleep(TimeSpan.FromSeconds(60));
            return 0;
        }

        // Emulate normal application startup for WPF pack URIs and application
        // metadata. WPF otherwise resolves /Icons/... against this runner executable.
        System.Reflection.Assembly.SetEntryAssembly(typeof(AvaloniaDesktop.App).Assembly);
        var invalidMode = args.Length == 3
            && args[2] != "--portable-only"
            && args[2] != "--assistant-project-live"
            && args[2] != "--node-styling-only"
            && args[2] != "--component-assistant-only"
            && args[2] != "--component-assistant-live"
            && args[2] != "--project-space-only"
            && args[2] != "--field-selection-only"
            && args[2] != "--list-view-edit-only"
            && args[2] != "--single-line-editors-only"
            && args[2] != "--dashboard-only"
            && args[2] != "--dashboard-local-variant-only"
            && args[2] != "--project-space-save-only"
            && args[2] != "--project-state-only"
            && args[2] != "--gradient-background-only"
            && args[2] != "--workspace-surfaces-only"
            && args[2] != "--updates-only"
            && args[2] != "--notification-options-only"
            && args[2] != "--project-open-errors-only"
            && args[2] != "--launcher-only"
            && args[2] != "--execution-views-only"
            && args[2] != "--password-editors-only"
            && args[2] != "--layout-save"
            && args[2] != "--save-only"
            && args[2] != "--quick-starts-only";
        if (args.Length < 2 || args.Length > 3 || invalidMode)
        {
            Console.Error.WriteLine("Usage: FlowBlox.Avalonia.IntegrationTests <results-directory> <example-project.fbprj> [--portable-only|--node-styling-only|--assistant-project-live|--component-assistant-only|--component-assistant-live|--project-space-only|--field-selection-only|--list-view-edit-only|--launcher-only|--dashboard-only|--dashboard-local-variant-only|--project-space-save-only|--project-state-only|--gradient-background-only|--workspace-surfaces-only|--updates-only|--notification-options-only|--project-open-errors-only|--single-line-editors-only|--quick-starts-only|--execution-views-only|--password-editors-only|--layout-save|--save-only]");
            return 2;
        }

        var directory = Path.GetFullPath(args[0]);
        var sourceProjectPath = Path.GetFullPath(args[1]);
        if (!File.Exists(sourceProjectPath))
        {
            Console.Error.WriteLine($"Project not found: {sourceProjectPath}");
            return 2;
        }

        try
        {
            Directory.CreateDirectory(directory);
            if (args.Length == 3 && args[2] == "--quick-starts-only")
                FlowBlox.Core.Constants.GlobalPaths.UseUserDataDirectory(Path.Combine(directory, "user-data"));
            // Prevent a failed startup from being mistaken for a previous successful run.
            var reportPath = Path.Combine(directory, "smoke-result.json");
            if (File.Exists(reportPath)) File.Delete(reportPath);
            var passed = false;
            using var portableHandler = new PortableReleaseScenarioHandler();
            using var portableClient = new System.Net.Http.HttpClient(portableHandler);
            var exitCode = global::FlowBlox.AvaloniaDesktop.Program.Run(Array.Empty<string>(), new DesktopStartupOptions
            {
                WorkspaceDirectory = directory,
                EnableInteractiveStartup = false,
                PortableReleaseService = new global::FlowBlox.AvaloniaDesktop.Services.Updates.GitHubReleaseService(portableClient),
                InstallerUpdateService = args.Length == 3 && (args[2] == "--updates-only" || args[2] == "--notification-options-only")
                    ? new InstallerUpdateScenarioService()
                    : null,
                UpdateShutdownService = args.Length == 3 && (args[2] == "--updates-only" || args[2] == "--notification-options-only")
                    ? new UpdateShutdownScenarioService()
                    : null,
                OnStarted = async window => passed = args.Length == 3 && args[2] == "--portable-only"
                    ? await new WorkspaceIntegrationChecks(window).RunPortableChecksAsync(directory, portableHandler)
                    : args.Length == 3 && args[2] == "--node-styling-only"
                    ? await new WorkspaceIntegrationChecks(window).RunNodeStylingAsync(directory)
                    : args.Length == 3 && args[2] == "--assistant-project-live"
                    ? await new WorkspaceIntegrationChecks(window).RunAssistantProjectLiveAsync(directory)
                    : args.Length == 3 && args[2] == "--project-state-only"
                    ? await new WorkspaceIntegrationChecks(window).RunProjectStateAsync(directory)
                    : args.Length == 3 && (args[2] == "--layout-save" || args[2] == "--save-only")
                    ? await new WorkspaceIntegrationChecks(window).LayoutAndSaveAsync(directory, sourceProjectPath, args[2] == "--layout-save")
                    : args.Length == 3 && args[2].StartsWith("--component-assistant", StringComparison.Ordinal)
                        ? await new WorkspaceIntegrationChecks(window).RunComponentAssistantAsync(directory, args[2] == "--component-assistant-live")
                    : await new WorkspaceIntegrationChecks(window).RunAsync(
                    directory, sourceProjectPath,
                    projectSpaceOnly: args.Length == 3 && args[2] == "--project-space-only",
                    fieldSelectionOnly: args.Length == 3 && args[2] == "--field-selection-only",
                    singleLineEditorsOnly: args.Length == 3 && args[2] == "--single-line-editors-only",
                    dashboardOnly: args.Length == 3 && args[2] == "--dashboard-only",
                    dashboardLocalVariantOnly: args.Length == 3 && args[2] == "--dashboard-local-variant-only",
                    projectSpaceSaveOnly: args.Length == 3 && args[2] == "--project-space-save-only",
                    gradientBackgroundOnly: args.Length == 3 && args[2] == "--gradient-background-only",
                    workspaceSurfacesOnly: args.Length == 3 && args[2] == "--workspace-surfaces-only",
                    updatesOnly: args.Length == 3 && args[2] == "--updates-only",
                    notificationOptionsOnly: args.Length == 3 && args[2] == "--notification-options-only",
                    projectOpenErrorsOnly: args.Length == 3 && args[2] == "--project-open-errors-only",
                    launcherOnly: args.Length == 3 && args[2] == "--launcher-only",
                    quickStartsOnly: args.Length == 3 && args[2] == "--quick-starts-only",
                    executionViewsOnly: args.Length == 3 && args[2] == "--execution-views-only",
                    passwordEditorsOnly: args.Length == 3 && args[2] == "--password-editors-only",
                    listViewEditOnly: args.Length == 3 && args[2] == "--list-view-edit-only")
            });
            return exitCode != 0 ? exitCode : passed ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
