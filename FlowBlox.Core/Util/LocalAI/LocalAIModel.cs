namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Bundled setup presets for the corresponding ONNX execution pipeline.
/// </summary>
public enum LocalAIModel
{
    Qwen3Instruct,
    Phi4Mini,
    ExtractiveQA,
    Phi4,
    Qwen3LargeInstruct,
    ContextSelection = 6,
    ContextSelectionBgeM3,
    TextClassification,
    TextEmbedding,
    Qwen3EightB
}
