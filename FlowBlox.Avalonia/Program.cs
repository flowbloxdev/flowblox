using FlowBlox.Core.Constants;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using FlowBlox.AvaloniaDesktop.Interop.Windows;
using FlowBlox.AvaloniaDesktop.Hosting;

namespace FlowBlox.AvaloniaDesktop;

internal static class Program
{
    internal static long StartupTimestamp { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        return Run(args, new DesktopStartupOptions());
    }

    internal static int Run(string[] args, DesktopStartupOptions options)
    {
        try
        {
            args = FlowBloxApplicationVersion.ConfigureFromArguments(args);
        }
        catch (ArgumentException exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Invalid application version override.", exception);
            Console.Error.WriteLine(exception.Message);
            return 2;
        }

        StartupTimestamp = Stopwatch.GetTimestamp();
        App.StartupOptions = options;
        var exitCode = AppBuilder.Configure<App>().UsePlatformDetect()
            .With(new Win32PlatformOptions { ShouldRenderOnUIThread = true, CompositionMode = new[] { Win32CompositionMode.RedirectionSurface } })
            .LogToTrace().StartWithClassicDesktopLifetime(args);
        System.Windows.Application.Current?.Shutdown();
        if (global::FlowBlox.AppWindow.AppWindow.RestartAfterExit)
            RestartApplication();
        else
            Services.Updates.InstallerUpdateLauncher.LaunchPending();
        return exitCode;
    }

    internal static CultureInfo? PrepareDesktop()
    {
        var fontDirectory = Path.Combine(AppContext.BaseDirectory, "data", "fonts");
        if (!FlowBlox.Core.Services.ApplicationStateService.Current.IsPortable && Directory.Exists(fontDirectory))
            foreach (var file in Directory.EnumerateFiles(fontDirectory).Where(x => x.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)))
                try { FontInstaller.InstallFontForCurrentUser(file); }
                catch (Exception ex) { FlowBloxLogManager.Instance.GetLogger().Error("Unable to install font.", ex); }

        var culture = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.UICulture)?.Value;
        if (!string.IsNullOrWhiteSpace(culture))
            try { return CultureInfo.GetCultureInfo(culture); }
            catch (CultureNotFoundException ex) { FlowBloxLogManager.Instance.GetLogger().Error("Invalid UI culture.", ex); }

        return null;
    }

    internal static void InitializeWorkspaceInterop()
    {
        // Create the WPF application on the UI thread for the hosted views.
        _ = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        Dock.Settings.DockSettings.ShowDockablePreviewOnDrag = false;
        // Native WPF child windows would otherwise cover Avalonia's in-tree drop indicators.
        Dock.Settings.DockSettings.UseFloatingDockAdorner = true;
    }

    private static void RestartApplication()
    {
        try
        {
            var executable = Environment.ProcessPath ?? throw new InvalidOperationException("The FlowBlox executable path is unavailable.");
            var startInfo = new ProcessStartInfo(executable) { UseShellExecute = false };
            var arguments = Environment.GetCommandLineArgs();
            var hostedByDotnet = string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet", StringComparison.OrdinalIgnoreCase);
            foreach (var argument in arguments.Skip(hostedByDotnet ? 0 : 1))
                startInfo.ArgumentList.Add(argument);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("The new FlowBlox process could not be started.");
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Could not restart FlowBlox.", exception);
        }
    }
}
