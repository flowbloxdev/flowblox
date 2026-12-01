using CommandLine;

namespace FlowBlox.CLI.Options;

[Verb("download-update", HelpText = "Download and cache an installer update without starting the desktop UI.")]
internal sealed class DownloadUpdateOptions
{
    [Option("installer-url", Required = true, HelpText = "HTTP or HTTPS installer URL.")]
    public string InstallerUrl { get; set; } = string.Empty;

    [Option("directory", Required = true, HelpText = "Update cache directory.")]
    public string Directory { get; set; } = string.Empty;

    [Option("target-version", Required = true, HelpText = "Installer version.")]
    public string Version { get; set; } = string.Empty;
}
