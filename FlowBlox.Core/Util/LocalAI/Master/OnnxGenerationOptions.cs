using FlowBlox.Core.Models.FlowBlocks.AI.TokenSelector;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxGenerationOptions
{
    public int MaxNewTokens { get; set; } = 200;
    public TokenSelectionStrategy TokenSelectionStrategy { get; set; }
    public float Temperature { get; set; }
    public float TopP { get; set; } = 1;
    public int TopK { get; set; } = 1;
}
