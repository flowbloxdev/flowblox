using FlowBlox.Core.Models.FlowBlocks;

namespace FlowBlox.Core.Models.Project;

/// <summary>
/// An input file offered by an ExecuteProject dependency.
/// </summary>
public sealed class FlowBloxInputFileSource
{
    public ExecuteProjectFlowBlock ExecuteProject { get; init; }
    public FlowBloxInputFile InputFile { get; init; }
    public string DisplayName => $"{InputFile.RelativePath} ({ExecuteProject.Name})";
}
