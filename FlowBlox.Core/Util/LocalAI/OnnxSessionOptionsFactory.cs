using FlowBlox.Core.Models.FlowBlocks.AI;
using Microsoft.ML.OnnxRuntime;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Configures ordinary ONNX sessions consistently for QA and embeddings.
/// DirectML requires sequential execution with memory patterns disabled.
/// </summary>
internal static class OnnxSessionOptionsFactory
{
    internal static SessionOptions Create(AiExecutionProviders provider)
    {
        var options = new SessionOptions();
        try
        {
            switch (provider)
            {
                case AiExecutionProviders.CUDA:
                    options.AppendExecutionProvider_CUDA();
                    break;
                case AiExecutionProviders.DirectML:
                    options.ExecutionMode = ExecutionMode.ORT_SEQUENTIAL;
                    options.EnableMemoryPattern = false;
                    options.AppendExecutionProvider_DML();
                    break;
                case AiExecutionProviders.OpenVINO:
                    options.AppendExecutionProvider_OpenVINO("GPU");
                    break;
            }
            return options;
        }
        catch
        {
            options.Dispose();
            throw;
        }
    }
}
