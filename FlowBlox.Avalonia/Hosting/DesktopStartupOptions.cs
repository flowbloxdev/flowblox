using FlowBlox.Core.Util.Updates;
using System;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.Services.Updates;

namespace FlowBlox.AvaloniaDesktop.Hosting;

/// <summary>Configures a hosted desktop session without changing interactive startup defaults.</summary>
internal sealed class DesktopStartupOptions
{
    public string WorkspaceDirectory { get; init; }
    public bool EnableInteractiveStartup { get; init; } = true;
    public IFlowBloxInstallerService InstallerUpdateService { get; init; }
    public GitHubReleaseService PortableReleaseService { get; init; }
    public IUpdateShutdownService UpdateShutdownService { get; init; }
    public Func<global::FlowBlox.AppWindow.AppWindow, Task> OnStarted { get; init; }
}
