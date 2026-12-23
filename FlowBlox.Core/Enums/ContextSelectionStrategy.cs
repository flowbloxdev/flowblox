using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Enums;

public enum ContextSelectionStrategy
{
    [Display(Name = "ContextSelectionStrategy_SourceCoverage", ResourceType = typeof(FlowBloxTexts))]
    SourceCoverage,

    [Display(Name = "ContextSelectionStrategy_HighestRelevance", ResourceType = typeof(FlowBloxTexts))]
    HighestRelevance,

    [Display(Name = "ContextSelectionStrategy_SourceCoverageWithNeighbors", ResourceType = typeof(FlowBloxTexts))]
    SourceCoverageWithNeighbors
}
