using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.AI.OnnxQA;
using FlowBlox.Core.Util.LocalAI;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace FlowBlox.Core.Util.Knowledge;

internal sealed class OnnxKnowledgeCompressor : IDisposable
{
    private readonly InferenceSession _session;
    private readonly OnnxQAModelTokenizer _tokenizer;

    internal OnnxKnowledgeCompressor(string modelFolder, AiExecutionProviders provider)
    {
        _tokenizer = OnnxQAModelTokenizer.Load(modelFolder);
        using var options = OnnxSessionOptionsFactory.Create(provider);
        options.IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
        _session = new InferenceSession(ResolveModelPath(modelFolder, provider), options);
        if (!_session.OutputMetadata.ContainsKey("logits"))
        {
            _session.Dispose();
            throw new InvalidDataException("Expected LLMLingua token-classification logits.");
        }
    }

    internal static string ResolveModelPath(string folder, AiExecutionProviders provider)
    {
        var quantized = Path.Combine(folder, "onnx", "model_int8.onnx");
        if (provider == AiExecutionProviders.Default && File.Exists(quantized))
            return quantized;

        var portable = Path.Combine(folder, "onnx", "model.onnx");
        if (File.Exists(portable))
            return portable;

        throw new FileNotFoundException($"Compatible compression model for {provider} is missing. Run download_knowledge_compression_model.py for this provider.", portable);
    }

    internal string Compress(
        string context,
        string question,
        int targetCharacters,
        CancellationToken cancellationToken,
        bool selectTechnicalSections = true)
    {
        var structured = selectTechnicalSections ? KnowledgeStructuredEvidence.Select(context, question) : null;
        if (structured != null)
            return structured;
        if (context.Length <= targetCharacters)
            return context;

        var tokens = _tokenizer.EncodeTokens(context);
        var maximum = Math.Min(512, _tokenizer.MaximumSequenceLength) - 2;
        var importance = new List<KnowledgeTextImportance>(tokens.Count);
        for (var offset = 0; offset < tokens.Count; offset += maximum)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(maximum, tokens.Count - offset);
            var ids = new long[count + 2];
            ids[0] = _tokenizer.ClassificationTokenId;
            ids[^1] = _tokenizer.SeparatorTokenId;
            for (var index = 0; index < count; index++)
                ids[index + 1] = tokens[offset + index].Id;

            var shape = new[] { 1, ids.Length };
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(ids, shape)),
                NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(Enumerable.Repeat(1L, ids.Length).ToArray(), shape))
            };
            if (_session.InputMetadata.ContainsKey("token_type_ids"))
                inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>(shape)));

            using var options = new RunOptions();
            using var cancellation = cancellationToken.Register(() => options.Terminate = true);
            using var result = _session.Run(inputs, ["logits"], options);
            cancellationToken.ThrowIfCancellationRequested();
            var logits = result.Single().AsTensor<float>();
            if (logits.Rank != 3 || logits.Dimensions[1] != ids.Length || logits.Dimensions[2] != 2)
                throw new InvalidDataException("Expected LLMLingua logits with shape [1, sequence, 2].");

            for (var index = 0; index < count; index++)
            {
                var token = tokens[offset + index];
                importance.Add(new KnowledgeTextImportance
                {
                    Start = token.Offset.Start.Value,
                    Length = token.Offset.End.Value - token.Offset.Start.Value,
                    Score = 1 / (1 + Math.Exp(logits[0, index + 1, 0] - logits[0, index + 1, 1]))
                });
            }
        }

        return KnowledgeEvidenceSelection.Select(context, question, targetCharacters, importance);
    }

    public void Dispose() => _session.Dispose();
}
