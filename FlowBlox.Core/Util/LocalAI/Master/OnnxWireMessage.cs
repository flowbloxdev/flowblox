using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxWireMessage
{
    public string Kind { get; set; } = string.Empty;
    public string RequestId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public FlowBloxLogLevel Level { get; set; }
    public string? ExceptionType { get; set; }
    public string? ExceptionDetails { get; set; }
    public bool IsSetupFailure { get; set; }
    public double? Score { get; set; }
    public OnnxInferenceResult? Result { get; set; }
}
