using FlowBlox.Core.Util.Knowledge.ContextSelection;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxInferenceResult
{
    public string Text { get; set; } = string.Empty;
    public string[] Texts { get; set; } = [];
    public float[][] Vectors { get; set; } = [];
    public ContextSelectionResult? Selection { get; set; }
    public string ModelInstanceId { get; set; } = string.Empty;
    public int MasterProcessId { get; set; }
}
