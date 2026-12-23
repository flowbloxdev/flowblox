using CommandLine;

namespace FlowBlox.CLI.Options;

[Verb("subflows", HelpText = "Inspect subflows or change local dependency version overrides.")]
internal sealed class SubFlowOptions
{
    [Value(0, Required = true, MetaName = "get|update")]
    public string Action { get; set; } = string.Empty;

    [Value(1, Required = true, MetaName = "project.fbprj")]
    public string ProjectFile { get; set; } = string.Empty;

    [Option("key", HelpText = "One or more call keys from the XML output.")]
    public IEnumerable<string> Keys { get; set; } = [];

    [Option("all", HelpText = "Update all eligible calls.")]
    public bool All { get; set; }

    [Option("source", HelpText = "configured, latest-stable-or-working, manual, prefer-local-working, or remote-working.")]
    public string? Source { get; set; }

    [Option("version", HelpText = "Positive stable version number for the manual source.")]
    public int? Version { get; set; }

    [Option("private", HelpText = "Use remembered Project Space credentials when reading the graph.")]
    public bool Private { get; set; }
}
