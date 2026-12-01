using System;
using System.IO;
using FlowBlox.AvaloniaDesktop.Hosting;

namespace FlowBlox.Avalonia.IntegrationTests;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Emulate normal application startup for WPF pack URIs and application
        // metadata. WPF otherwise resolves /Icons/... against this runner executable.
        System.Reflection.Assembly.SetEntryAssembly(typeof(AvaloniaDesktop.App).Assembly);
        var invalidMode = args.Length == 3
            && args[2] != "--assistant-project-live"
            && args[2] != "--node-styling-only"
            && args[2] != "--component-assistant-only"
            && args[2] != "--component-assistant-live"
            && args[2] != "--project-space-only"
            && args[2] != "--field-selection-only"
            && args[2] != "--list-view-edit-only"
            && args[2] != "--single-line-editors-only"
            && args[2] != "--dashboard-only"
            && args[2] != "--launcher-only"
            && args[2] != "--execution-views-only"
            && args[2] != "--password-editors-only"
            && args[2] != "--layout-save"
            && args[2] != "--save-only"
            && args[2] != "--quick-starts-only";
        if (args.Length < 2 || args.Length > 3 || invalidMode)
        {
            Console.Error.WriteLine("Usage: FlowBlox.Avalonia.IntegrationTests <results-directory> <example-project.fbprj> [--node-styling-only|--assistant-project-live|--component-assistant-only|--component-assistant-live|--project-space-only|--field-selection-only|--list-view-edit-only|--launcher-only|--dashboard-only|--single-line-editors-only|--quick-starts-only|--execution-views-only|--password-editors-only|--layout-save|--save-only]");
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
            // Prevent a failed startup from being mistaken for a previous successful run.
            var reportPath = Path.Combine(directory, "smoke-result.json");
            if (File.Exists(reportPath)) File.Delete(reportPath);
            var passed = false;
            var exitCode = global::FlowBlox.AvaloniaDesktop.Program.Run(Array.Empty<string>(), new DesktopStartupOptions
            {
                WorkspaceDirectory = directory,
                EnableInteractiveStartup = false,
                OnStarted = async window => passed = args.Length == 3 && args[2] == "--node-styling-only"
                    ? await new WorkspaceIntegrationChecks(window).RunNodeStylingAsync(directory)
                    : args.Length == 3 && args[2] == "--assistant-project-live"
                    ? await new WorkspaceIntegrationChecks(window).RunAssistantProjectLiveAsync(directory)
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
