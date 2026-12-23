using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.Core.Models.FlowBlocks.AI;

/// <summary>Flow block configured with a model folder through the Local AI setup.</summary>
[Display(Name = "OnnxModelFlowBlock_SetupName", ResourceType = typeof(FlowBloxTexts))]
public abstract class OnnxModelFlowBlock : BaseSingleResultFlowBlock
{
    public abstract string ModelFolder { get; set; }

    public override FlowBlockCategory GetCategory() => FlowBlockCategory.LocalAI;
}
