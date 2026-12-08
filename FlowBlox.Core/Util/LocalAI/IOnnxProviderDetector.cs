using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Detects a usable execution provider without loading or locking an ONNX runtime.
/// </summary>
public interface IOnnxProviderDetector
{
    AiExecutionProviders Detect();
}
