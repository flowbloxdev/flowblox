using CommandLine;

namespace FlowBlox.CLI.Options;

[Verb("prepare-update", HelpText = "Cooperatively stop processes and services belonging to an installation.")]
internal sealed class PrepareUpdateOptions
{
    [Option("installation-directory", Required = true, HelpText = "FlowBlox installation directory.")]
    public string InstallationDirectory { get; set; } = string.Empty;

    [Option("parent-process-id", Required = true, HelpText = "Desktop process to leave running during preparation.")]
    public int ParentProcessId { get; set; }
}
