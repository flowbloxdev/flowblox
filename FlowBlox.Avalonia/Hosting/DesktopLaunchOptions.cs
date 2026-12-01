using CommandLine;

namespace FlowBlox.AvaloniaDesktop.Hosting
{
    internal sealed class DesktopLaunchOptions
    {
        [Option('p', "project", Required = false, HelpText = "Set path to project file.")]
        public string ProjectFile { get; set; }

        [Option('s', "projectSpaceGuid", Required = false, HelpText = "Set ProjectSpace GUID.")]
        public string ProjectSpaceGuid { get; set; }
    }
}