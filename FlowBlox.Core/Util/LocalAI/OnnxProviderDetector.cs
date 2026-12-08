using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBlox.Core.Util.LocalAI;

public sealed class OnnxProviderDetector : IOnnxProviderDetector
{
    private readonly IOnnxHardwareProbe _onnxHardwareProbe;

    public OnnxProviderDetector(IOnnxHardwareProbe onnxHardwareProbe)
    {
        _onnxHardwareProbe = onnxHardwareProbe;
    }

    public AiExecutionProviders Detect()
    {
        if (_onnxHardwareProbe.SupportsCuda())
            return AiExecutionProviders.CUDA;

        if (_onnxHardwareProbe.SupportsAmdDirectML())
            return AiExecutionProviders.DirectML;

        return AiExecutionProviders.Default;
    }
}
