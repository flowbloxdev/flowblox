using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using CommandLine;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Logging;
using FlowBlox.AvaloniaDesktop.Hosting;

namespace FlowBlox.AvaloniaDesktop;

public partial class App : Application
{
    internal static DesktopStartupOptions StartupOptions { get; set; } = new();
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = global::Avalonia.Controls.ShutdownMode.OnMainWindowClose;
            var splash = new SplashWindow();
            desktop.MainWindow = splash;
            splash.Opened += async (_, _) =>
            {
                try
                {
                    // Yield to the dispatcher so the splash can render before workspace setup.
                    await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                    var splashTime = Stopwatch.GetElapsedTime(Program.StartupTimestamp);
                    var culture = await Task.Run(Program.PrepareDesktop);
                    if (culture != null)
                    {
                        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
                        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
                        splash.RefreshTagline();
                    }

                    Program.InitializeWorkspaceInterop();
                    var interopTime = Stopwatch.GetElapsedTime(Program.StartupTimestamp);
                    await Task.Run(AppWindow.AppWindow.InitApp);
                    var servicesTime = Stopwatch.GetElapsedTime(Program.StartupTimestamp);
                    if (StartupOptions.EnableInteractiveStartup)
                        await new FlowBloxAutoLoginExecutor().TryAutoLoginAsync();
                    var loginTime = Stopwatch.GetElapsedTime(Program.StartupTimestamp);
                    var window = AppWindow.AppWindow.Instance;
                    new Parser().ParseArguments<DesktopLaunchOptions>(desktop.Args ?? Array.Empty<string>()).WithParsed(options =>
                    {
                        window.SetProjectFile(options.ProjectFile);
                        window.SetProjectSpaceGuid(options.ProjectSpaceGuid);
                    });
                    desktop.MainWindow = window;
                    window.Show();
                    splash.Complete();
                    var workspaceTime = Stopwatch.GetElapsedTime(Program.StartupTimestamp);
                    FlowBloxLogManager.Instance.GetLogger().Info(
                        $"Desktop startup: splash dispatched after {splashTime.TotalMilliseconds:F0} ms, "
                        + $"fonts/options/WPF {(interopTime - splashTime).TotalMilliseconds:F0} ms, "
                        + $"service initialization {(servicesTime - interopTime).TotalMilliseconds:F0} ms, "
                        + $"automatic sign-in {(loginTime - servicesTime).TotalMilliseconds:F0} ms, "
                        + $"workspace shown after {workspaceTime.TotalMilliseconds:F0} ms.");
                    if (StartupOptions.OnStarted != null) await StartupOptions.OnStarted(window);
                }
                catch (Exception ex)
                {
                    FlowBloxLogManager.Instance.GetLogger().Error("Application initialization failed.", ex);
                    if (StartupOptions.EnableInteractiveStartup) splash.ShowError(ex);
                    else desktop.Shutdown(1);
                }
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
