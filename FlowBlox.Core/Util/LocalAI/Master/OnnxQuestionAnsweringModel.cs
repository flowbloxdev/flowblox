using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;
using FlowBlox.Core.Models.FlowBlocks.AI.OnnxQA;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxQuestionAnsweringModel : IDisposable
{
    private readonly InferenceSession _session;
    private readonly OnnxModelTokenizer _tokenizer;

    internal OnnxQuestionAnsweringModel(string folder, AiExecutionProviders provider)
    {
        using var options = OnnxSessionOptionsFactory.Create(provider);
        _session = new InferenceSession(ResolveModelPath(folder), options);
        try
        {
            _tokenizer = OnnxModelTokenizer.Load(folder);
            ValidateModelContract(_session);
        }
        catch
        {
            _session.Dispose();
            throw;
        }
    }

    public void Dispose() => _session.Dispose();

    internal string Answer(string question, string context, OnnxQuestionAnsweringOptions options, CancellationToken cancellationToken)
    {
        if (_session == null || _tokenizer == null)
            throw new InvalidOperationException("The ONNX QA model is not initialized.");

        var questionTokens = _tokenizer.EncodeTokens(question);
        var contextTokens = _tokenizer.EncodeTokens(context);
        var contextCapacity = _tokenizer.GetAvailableContextTokenCount(questionTokens.Count, options.MaxSequenceLength);
        if (contextCapacity <= 0)
            throw new InvalidOperationException("The question is too long for the configured maximum sequence length.");
        if (options.DocumentStride >= contextCapacity)
            throw new InvalidOperationException("DocumentStride must be smaller than the number of context tokens in a window.");

        OnnxQASpanCandidate bestSpan = null;
        var bestNullScore = float.PositiveInfinity;
        var windowStep = Math.Max(1, contextCapacity - options.DocumentStride);

        for (var contextOffset = 0; contextOffset < contextTokens.Count; contextOffset += windowStep)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var contextCount = Math.Min(contextCapacity, contextTokens.Count - contextOffset);
            var window = _tokenizer.BuildWindow(questionTokens, contextTokens, contextOffset, contextCount);
            var (startLogits, endLogits) = RunModel(window, cancellationToken);

            var nullScore = startLogits[0] + endLogits[0];
            bestNullScore = Math.Min(bestNullScore, nullScore);

            var candidate = OnnxQASpanSelector.SelectBestSpan(
                startLogits,
                endLogits,
                window,
                contextTokens,
                options.MaxAnswerLength);
            if (candidate != null && (bestSpan == null || candidate.Score > bestSpan.Score))
                bestSpan = candidate;

            if (contextOffset + contextCount >= contextTokens.Count)
                break;
        }

        if (bestSpan == null ||
            (options.AllowNoAnswer && bestNullScore - bestSpan.Score > options.NoAnswerThreshold))
            return string.Empty;

        var start = Math.Clamp(bestSpan.CharacterStart, 0, context.Length);
        var end = Math.Clamp(bestSpan.CharacterEnd, start, context.Length);
        return context[start..end];
    }

    private (float[] StartLogits, float[] EndLogits) RunModel(OnnxEncodedWindow window, CancellationToken cancellationToken)
    {
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input_ids", CreateTensor(window.InputIds)),
            NamedOnnxValue.CreateFromTensor("attention_mask", CreateTensor(window.AttentionMask))
        };

        if (_session.InputMetadata.ContainsKey("token_type_ids"))
            inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", CreateTensor(window.TokenTypeIds)));

        using var runOptions = new RunOptions();
        using var cancellation = cancellationToken.Register(() => runOptions.Terminate = true);
        using var results = _session.Run(inputs, ["start_logits", "end_logits"], runOptions);
        cancellationToken.ThrowIfCancellationRequested();
        var startLogits = results.First(result => result.Name == "start_logits").AsEnumerable<float>().ToArray();
        var endLogits = results.First(result => result.Name == "end_logits").AsEnumerable<float>().ToArray();
        return (startLogits, endLogits);
    }

    private static DenseTensor<long> CreateTensor(IReadOnlyList<long> values)
    {
        var tensor = new DenseTensor<long>(new[] { 1, values.Count });
        for (var index = 0; index < values.Count; index++)
            tensor[0, index] = values[index];
        return tensor;
    }

    private static void ValidateModelContract(InferenceSession session)
    {
        foreach (var input in new[] { "input_ids", "attention_mask" })
        {
            if (!session.InputMetadata.ContainsKey(input))
                throw new InvalidDataException($"The ONNX model does not expose the required input '{input}'.");
        }

        foreach (var output in new[] { "start_logits", "end_logits" })
        {
            if (!session.OutputMetadata.ContainsKey(output))
                throw new InvalidDataException($"The ONNX model does not expose the required output '{output}'.");
        }
    }

    private static string ResolveModelPath(string modelFolder)
    {
        var preferredPath = Path.Combine(modelFolder, "model.onnx");
        if (File.Exists(preferredPath))
            return preferredPath;

        var models = Directory.GetFiles(modelFolder, "*.onnx", SearchOption.TopDirectoryOnly);
        return models.Length == 1
            ? models[0]
            : throw new FileNotFoundException("The model folder must contain model.onnx or exactly one ONNX file.");
    }


}
