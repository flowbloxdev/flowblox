using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.Components.Knowledge.VectorStores;

public enum KnowledgeContextMode
{
    [Display(Name = "KnowledgeContextMode_MatchOnly", ResourceType = typeof(FlowBloxTexts))]
    MatchOnly,

    [Display(Name = "KnowledgeContextMode_Compact", ResourceType = typeof(FlowBloxTexts))]
    Compact,

    [Display(Name = "KnowledgeContextMode_Balanced", ResourceType = typeof(FlowBloxTexts))]
    Balanced,

    [Display(Name = "KnowledgeContextMode_Detailed", ResourceType = typeof(FlowBloxTexts))]
    Detailed
}
