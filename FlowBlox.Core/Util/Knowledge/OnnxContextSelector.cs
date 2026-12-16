using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;
using FlowBlox.Core.Util.LocalAI;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace FlowBlox.Core.Util.Knowledge;

internal sealed class OnnxContextSelector : IDisposable
{
    private readonly InferenceSession _session;
    private readonly OnnxModelTokenizer _tokenizer;
    private readonly string _scoreModelIdentity;

    internal OnnxContextSelector(string modelFolder, AiExecutionProviders provider)
    {
        _tokenizer = OnnxModelTokenizer.Load(modelFolder);
        var modelPath = ResolveModelPath(modelFolder, provider);
        _scoreModelIdentity = provider + ":" + Path.GetFullPath(modelPath);
        using var options = OnnxSessionOptionsFactory.Create(provider);
        options.IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
        _session = new InferenceSession(modelPath, options);
        if (!_session.OutputMetadata.ContainsKey("logits"))
        {
            _session.Dispose();
            throw new InvalidDataException("Expected cross-encoder relevance logits.");
        }
    }

    internal static string ResolveModelPath(string folder, AiExecutionProviders provider)
    {
        if (provider == AiExecutionProviders.Default)
        {
            foreach (var name in new[] { "model_quint8_avx2.onnx", "model_int8.onnx", "model_q4.onnx" })
            {
                var quantized = Path.Combine(folder, "onnx", name);
                if (File.Exists(quantized))
                    return quantized;
            }
        }

        var portable = Path.Combine(folder, "onnx", "model.onnx");
        if (File.Exists(portable))
            return portable;

        var portableHalf = Path.Combine(folder, "onnx", "model_fp16.onnx");
        if (File.Exists(portableHalf))
            return portableHalf;

        throw new FileNotFoundException(
            $"Compatible selection model for {provider} is missing. Run download_context_selection_model.py for this provider.",
            portable);
    }

    internal ContextSelectionResult Select(
        string context,
        string prompt,
        ContextSelectionOptions options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (context.Length <= options.TargetCharacters && !options.MinimumScore.HasValue)
            return new ContextSelectionResult { Text = context };

        var promptTokens = EncodeTokens(prompt);
        var maximumContextTokens = _tokenizer.GetAvailableContextTokenCount(promptTokens.Count, options.ContextWindowTokens);
        var passages = new List<ContextPassage>();
        var scoreCache = new ContextWindowScoreCache();
        var evaluatedWindows = 0;
        foreach (var source in ContextSourceRanges.Split(context, options.SourceSeparator, options.SourceHeaderLines))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var header = context.Substring(source.Start, source.HeaderLength);
            var bodyStart = source.Start + source.HeaderLength;
            var body = context.Substring(bodyStart, source.Length - source.HeaderLength);
            var tokens = EncodeTokens(body);
            if (tokens.Count == 0)
            {
                if (header.Length > 0)
                {
                    passages.Add(new ContextPassage
                    {
                        Start = source.Start,
                        Length = source.HeaderLength,
                        Score = ScoreCached(
                            prompt,
                            header,
                            options.ContextWindowTokens,
                            scoreCache,
                            ref evaluatedWindows,
                            cancellationToken)
                    });
                }
                continue;
            }

            var availableTokens = maximumContextTokens - EncodeTokens(header).Count - 2;
            if (availableTokens < 32)
                throw new InvalidDataException("Prompt and source header leave fewer than 32 tokens for context; increase the window or shorten the prompt.");

            for (var offset = 0; offset < tokens.Count;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(availableTokens, tokens.Count - offset);
                var start = offset == 0 ? 0 : tokens[offset].Offset.Start.Value;
                var end = offset + count == tokens.Count
                    ? body.Length
                    : tokens[offset + count].Offset.Start.Value;
                if (end > start)
                {
                    passages.Add(new ContextPassage
                    {
                        Start = bodyStart + start,
                        Length = end - start,
                        HeaderStart = source.Start,
                        HeaderLength = source.HeaderLength,
                        Score = ScoreCached(
                            prompt,
                            header + body[start..end],
                            options.ContextWindowTokens,
                            scoreCache,
                            ref evaluatedWindows,
                            cancellationToken)
                    });
                }
                if (offset + count >= tokens.Count)
                    break;

                // Overlapping windows retain neighboring context without crossing a source boundary.
                offset += Math.Max(1, count - Math.Min(128, count / 4));
            }
        }

        var passing = passages
            .Where(passage => !options.MinimumScore.HasValue || passage.Score >= options.MinimumScore.Value)
            .ToArray();
        return new ContextSelectionResult
        {
            Text = ContextPassageSelection.Select(context, options.TargetCharacters, passing),
            CandidateCount = passages.Count,
            EvaluatedWindowCount = evaluatedWindows,
            PassingCandidateCount = passing.Length
        };
    }

    private double ScoreCached(
        string prompt,
        string window,
        int maximumTokens,
        ContextWindowScoreCache cache,
        ref int evaluatedWindows,
        CancellationToken cancellationToken)
    {
        var evaluated = false;
        var score = cache.GetOrAdd(
            _scoreModelIdentity,
            prompt,
            window,
            maximumTokens,
            () =>
            {
                evaluated = true;
                return Score(BuildInput(prompt, window, maximumTokens), cancellationToken);
            },
            cancellationToken);
        if (evaluated)
            evaluatedWindows++;

        return score;
    }

    private IReadOnlyList<Microsoft.ML.Tokenizers.EncodedToken> EncodeTokens(string text)
    {
        return _tokenizer.EncodeTokens(text);
    }

    private OnnxRerankerInput BuildInput(string prompt, string passage, int maximumTokens)
    {
        var promptTokens = _tokenizer.EncodeTokens(prompt);
        var passageTokens = _tokenizer.EncodeTokens(passage);
        var available = _tokenizer.GetAvailableContextTokenCount(promptTokens.Count, maximumTokens);
        if (passageTokens.Count > available)
            throw new InvalidDataException("The complete relevance input exceeds the model window.");

        var window = _tokenizer.BuildWindow(promptTokens, passageTokens, 0, passageTokens.Count);
        return new OnnxRerankerInput
        {
            InputIds = window.InputIds,
            AttentionMask = window.AttentionMask,
            TokenTypeIds = window.TokenTypeIds
        };
    }

    private double Score(OnnxRerankerInput window, CancellationToken cancellationToken)
    {
        var shape = new[] { 1, window.InputIds.Length };
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(window.InputIds, shape)),
            NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(window.AttentionMask, shape))
        };
        if (_session.InputMetadata.ContainsKey("token_type_ids"))
        {
            var tokenTypes = window.TokenTypeIds ?? new long[window.InputIds.Length];
            inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>(tokenTypes, shape)));
        }

        using var options = new RunOptions();
        using var cancellation = cancellationToken.Register(() => options.Terminate = true);
        using var result = _session.Run(inputs, ["logits"], options);
        cancellationToken.ThrowIfCancellationRequested();
        var logits = result.Single().AsTensor<float>();
        if (logits.Rank != 2 || logits.Dimensions[0] != 1 || logits.Dimensions[1] != 1)
            throw new InvalidDataException("Expected cross-encoder logits with shape [1, 1].");

        var score = logits[0, 0];
        if (!float.IsFinite(score))
            throw new InvalidDataException("Cross-encoder returned a non-finite relevance score.");

        return score >= 0
            ? 1 / (1 + Math.Exp(-score))
            : Math.Exp(score) / (1 + Math.Exp(score));
    }

    public void Dispose()
    {
        _session.Dispose();
    }
}
