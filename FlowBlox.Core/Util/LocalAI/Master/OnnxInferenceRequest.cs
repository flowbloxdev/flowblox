using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Util.Knowledge.ContextSelection;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxInferenceRequest
{
    public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
    public OnnxModelKind ModelKind { get; set; }
    public OnnxOperation Operation { get; set; }
    public string ModelFolder { get; set; } = string.Empty;
    public AiExecutionProviders Provider { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string Categories { get; set; } = string.Empty;
    public string[] Texts { get; set; } = [];
    public int MaximumTokens { get; set; } = 512;
    public int ChunkSize { get; set; }
    public int ChunkOverlap { get; set; }
    public OnnxGenerationOptions Generation { get; set; } = new();
    public OnnxQuestionAnsweringOptions QuestionAnswering { get; set; } = new();
    public ContextSelectionOptions Selection { get; set; } = new();
    public bool ReduceContextOnClient { get; set; }
    public bool AllowOverlappingPassageScores { get; set; }
}
