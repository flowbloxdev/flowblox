using System.Diagnostics;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Util.LocalAI.Master;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;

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
        _session = new InferenceSession(modelPath, options);
        if (!_session.OutputMetadata.ContainsKey("logits"))
        {
            _session.Dispose();
            throw new InvalidDataException("Expected cross-encoder relevance logits.");
        }
    }

    internal static string ResolveModelPath(string folder, AiExecutionProviders provider)
    {
        if (provider == AiExecutionProviders.CPU)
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
            $"Compatible selection model for {provider} is missing. Run download_mmarco_minilmv2_onnx.py for this provider.",
            portable);
    }

    internal ContextSelectionResult Select(
        string context,
        string prompt,
        ContextSelectionOptions options,
        OnnxInferenceContext inference)
    {
        var cancellationToken = inference.CancellationToken;
        cancellationToken.ThrowIfCancellationRequested();
        if (context.Length <= options.TargetCharacters && !options.MinimumScore.HasValue)
            return new ContextSelectionResult { Text = context };

        inference.Report("ONNX context selection: Preparing sources and prompt.");
        var promptTokens = EncodeTokens(prompt);
        var repeatedPassageEvaluations = 0;
        if (options.RepeatedPassages != null)
        {
            context = RepeatedPassageFilter.Apply(context, options, passage =>
            {
                var input = TryBuildInput(promptTokens, EncodeTokens(passage), options.ContextWindowTokens);
                // An incomplete passage cannot be judged safely for removal.
                if (input == null)
                    return null;

                repeatedPassageEvaluations++;
                return Score(input, cancellationToken);
            }, inference);
            if (context.Length <= options.TargetCharacters && !options.MinimumScore.HasValue)
                return new ContextSelectionResult
                {
                    Text = context,
                    RepeatedPassageEvaluationCount = repeatedPassageEvaluations
                };
        }

        var sources = ContextSourceRanges.Split(context, options.SourceSeparator, options.SourceHeaderLines);
        var maximumContextTokens = _tokenizer.GetAvailableContextTokenCount(promptTokens.Count, options.ContextWindowTokens);
        var passages = new List<ContextPassage>();
        var scoreCache = new ContextWindowScoreCache();
        var evaluatedWindows = 0;
        var reusedScores = 0;
        inference.Report($"ONNX context selection: Scoring relevance across {sources.Count} sources.");
        var progressTimer = Stopwatch.StartNew();

        for (var sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReportScoringProgress(inference, progressTimer, sourceIndex + 1, sources.Count, passages.Count);
            var source = sources[sourceIndex];
            var header = context.Substring(source.Start, source.HeaderLength);
            var bodyStart = source.Start + source.HeaderLength;
            var body = context.Substring(bodyStart, source.Length - source.HeaderLength);
            var tokens = EncodeTokens(body);
            if (tokens.Count == 0)
            {
                if (header.Length > 0)
                {
                    var headerTokens = EncodeTokens(header);
                    if (headerTokens.Count > maximumContextTokens)
                        throw new InvalidDataException("The source header exceeds the model window.");

                    AddPassage(new ContextPassage
                    {
                        SourceStart = source.Start,
                        Start = source.Start,
                        Length = source.HeaderLength,
                    }, header, headerTokens);
                }
                continue;
            }

            var availableTokens = maximumContextTokens - EncodeTokens(header).Count - 2;
            if (availableTokens < 32)
                throw new InvalidDataException("Prompt and source header leave fewer than 32 tokens for context; increase the window or shorten the prompt.");

            var offset = 0;
            var windowIndex = 0;
            while (offset < tokens.Count)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReportScoringProgress(inference, progressTimer, sourceIndex + 1, sources.Count, passages.Count);
                var count = Math.Min(availableTokens, tokens.Count - offset);
                var start = offset == 0 ? 0 : tokens[offset].Offset.Start.Value;
                while (count > 0)
                {
                    var end = offset + count == tokens.Count
                        ? body.Length
                        : tokens[offset + count].Offset.Start.Value;
                    if (end <= start)
                        break;

                    // Tokenizing a sliced body together with its header can differ from counting them separately.
                    // Shorten the actual excerpt so the scored text and the selectable text always match.
                    var window = header + body[start..end];
                    var windowTokens = EncodeTokens(window);
                    var excess = windowTokens.Count - maximumContextTokens;
                    if (excess > 0)
                    {
                        if (count == 1)
                        {
                            // Normalization can map a single token interval to a much larger original range.
                            // Split that range by verified character boundaries so its text is still considered.
                            foreach (var piece in SplitOversizedRange(header, body, start, end, maximumContextTokens, cancellationToken))
                            {
                                AddPassage(new ContextPassage
                                {
                                    SourceStart = source.Start,
                                    WindowIndex = windowIndex++,
                                    Start = bodyStart + piece.Start,
                                    Length = piece.Length,
                                    HeaderStart = source.Start,
                                    HeaderLength = source.HeaderLength
                                }, piece.Window, piece.Tokens);
                            }
                            break;
                        }

                        count -= Math.Min(excess, Math.Max(1, count / 2));
                        continue;
                    }

                    AddPassage(new ContextPassage
                    {
                        SourceStart = source.Start,
                        WindowIndex = windowIndex++,
                        Start = bodyStart + start,
                        Length = end - start,
                        HeaderStart = source.Start,
                        HeaderLength = source.HeaderLength,
                    }, window, windowTokens);
                    break;
                }
                if (offset + count >= tokens.Count)
                    break;

                // Overlapping windows retain neighboring context without crossing a source boundary.
                offset += Math.Max(1, count - Math.Min(128, count / 4));
            }
        }

        inference.Report($"ONNX context selection: Selecting passages from {passages.Count} scored windows using {options.Strategy}.");

        var passing = passages
            .Where(passage => !options.MinimumScore.HasValue || passage.Score >= options.MinimumScore.Value)
            .ToArray();
        return new ContextSelectionResult
        {
            Text = ContextPassageSelection.Select(context, options.TargetCharacters, passing, options.Strategy),
            CandidateCount = passages.Count,
            EvaluatedWindowCount = evaluatedWindows,
            RepeatedPassageEvaluationCount = repeatedPassageEvaluations,
            PassingCandidateCount = passing.Length,
            ReusedScoreCount = reusedScores
        };
        void AddPassage(ContextPassage passage, string window, IReadOnlyList<EncodedToken> windowTokens)
        {
            passage.Score = ScoreCached(
                prompt,
                window,
                options.ContextWindowTokens,
                scoreCache,
                () => BuildInput(promptTokens, windowTokens),
                ref evaluatedWindows,
                ref reusedScores,
                cancellationToken);
            passages.Add(passage);
        }
    }

    private IEnumerable<(int Start, int Length, string Window, IReadOnlyList<EncodedToken> Tokens)> SplitOversizedRange(
        string header,
        string body,
        int start,
        int end,
        int maximumContextTokens,
        CancellationToken cancellationToken)
    {
        while (start < end)
        {
            var length = Math.Min(end - start, maximumContextTokens * 4);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (length > 1 && start + length < end && char.IsSurrogatePair(body, start + length - 1))
                    length--;

                var window = header + body.Substring(start, length);
                var tokens = EncodeTokens(window);
                if (tokens.Count <= maximumContextTokens)
                {
                    yield return (start, length, window, tokens);
                    break;
                }

                if (length <= 2)
                    throw new InvalidDataException("The source header leaves no room for a complete context character.");

                length /= 2;
            }
            start += length;
        }
    }

    private static void ReportScoringProgress(
        OnnxInferenceContext inference,
        Stopwatch progressTimer,
        int sourceNumber,
        int sourceCount,
        int scoredWindows)
    {
        if (progressTimer.Elapsed < TimeSpan.FromSeconds(2))
            return;

        inference.Report($"ONNX context selection progress: Source {sourceNumber}/{sourceCount}, {scoredWindows} windows scored.");
        progressTimer.Restart();
    }

    private double ScoreCached(
        string prompt,
        string window,
        int maximumTokens,
        ContextWindowScoreCache cache,
        Func<OnnxRerankerInput> buildInput,
        ref int evaluatedWindows,
        ref int reusedScores,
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
                return Score(buildInput(), cancellationToken);
            },
            cancellationToken);
        if (evaluated)
            evaluatedWindows++;
        else
            reusedScores++;

        return score;
    }

    private IReadOnlyList<EncodedToken> EncodeTokens(string text)
    {
        return _tokenizer.EncodeTokens(text);
    }

    private OnnxRerankerInput? TryBuildInput(
        IReadOnlyList<EncodedToken> promptTokens,
        IReadOnlyList<EncodedToken> passageTokens,
        int maximumTokens)
    {
        var available = _tokenizer.GetAvailableContextTokenCount(promptTokens.Count, maximumTokens);
        if (passageTokens.Count > available)
            return null;

        return BuildInput(promptTokens, passageTokens);
    }

    private OnnxRerankerInput BuildInput(
        IReadOnlyList<EncodedToken> promptTokens,
        IReadOnlyList<EncodedToken> passageTokens)
    {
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
