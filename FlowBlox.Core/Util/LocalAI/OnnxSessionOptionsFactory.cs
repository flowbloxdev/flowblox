using System.Text.Json;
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
                    AppendOpenVino(options);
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

    private static void AppendOpenVino(SessionOptions options)
    {
        var cacheDirectory = OpenVinoCacheSettings.GetDirectory();
        if (cacheDirectory == null)
        {
            options.AppendExecutionProvider_OpenVINO("GPU");
            return;
        }

        options.AppendExecutionProvider("OpenVINO", new Dictionary<string, string>
        {
            ["device_type"] = "GPU",
            ["load_config"] = JsonSerializer.Serialize(new
                {
                    GPU = new
                    {
                        CACHE_DIR = cacheDirectory
                    }
                })
        });
    }
}
