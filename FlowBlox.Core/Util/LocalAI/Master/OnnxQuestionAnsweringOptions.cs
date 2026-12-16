namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxQuestionAnsweringOptions
{
    public int MaxSequenceLength { get; set; } = 384;
    public int DocumentStride { get; set; } = 128;
    public int MaxAnswerLength { get; set; } = 30;
    public bool AllowNoAnswer { get; set; }
    public float NoAnswerThreshold { get; set; }
}
