using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Scores configurable NLI hypotheses without autoregressive text generation.
/// </summary>
internal sealed class OnnxTextClassifier : IDisposable
{
    private readonly OnnxModelTokenizer _tokenizer;
    private readonly InferenceSession _session;
    private readonly int _entailmentIndex;

    internal OnnxTextClassifier(string folder, AiExecutionProviders provider)
    {
        _tokenizer = OnnxModelTokenizer.Load(folder);
        _entailmentIndex = ReadEntailmentIndex(File.ReadAllText(Path.Combine(folder, "config.json")));
        var model = ResolveModelPath(folder, provider);

        using var options = OnnxSessionOptionsFactory.Create(provider);
        options.IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
        _session = new InferenceSession(model, options);
        if (!_session.OutputMetadata.ContainsKey("logits"))
        {
            _session.Dispose();
            throw new InvalidDataException("The NLI model must expose logits.");
        }
    }

    internal static string ResolveModelPath(string folder, AiExecutionProviders provider)
    {
        if (provider == AiExecutionProviders.Default)
        {
            foreach (var name in new[] { "model_int8.onnx", "model_quantized.onnx" })
            {
                var quantized = Path.Combine(folder, "onnx", name);
                if (File.Exists(quantized))
                    return quantized;
            }
        }

        var portable = Path.Combine(folder, "onnx", "model.onnx");
        if (File.Exists(portable))
            return portable;

        throw new FileNotFoundException(
            $"Compatible NLI model for {provider} is missing. Run download_text_classification_model.py for this provider.",
            portable);
    }

    internal string Classify(
        string text,
        IReadOnlyList<OnnxClassificationCategory> categories,
        int maximumTokens,
        CancellationToken cancellationToken)
    {
        var premise = _tokenizer.EncodeTokens(text);
        var scores = new List<float>(categories.Count);
        foreach (var category in categories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hypothesis = _tokenizer.EncodeTokens(category.Hypothesis);
            if (hypothesis.Count > _tokenizer.GetAvailableContextTokenCount(premise.Count, maximumTokens))
                throw new InvalidDataException("The complete text and classification hypothesis exceed the model window.");

            var input = _tokenizer.BuildWindow(premise, hypothesis, 0, hypothesis.Count);
            var shape = new[] { 1, input.InputIds.Length };
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(input.InputIds, shape)),
                NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(input.AttentionMask, shape))
            };
            if (_session.InputMetadata.ContainsKey("token_type_ids"))
                inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>(input.TokenTypeIds, shape)));

            using var options = new RunOptions();
            using var cancellation = cancellationToken.Register(() => options.Terminate = true);
            using var output = _session.Run(inputs, ["logits"], options);
            cancellationToken.ThrowIfCancellationRequested();
            var logits = output.Single().AsTensor<float>();
            if (logits.Rank != 2 || logits.Dimensions[0] != 1 || logits.Dimensions[1] <= _entailmentIndex)
                throw new InvalidDataException("Expected NLI logits with shape [1, labels].");

            scores.Add(logits[0, _entailmentIndex]);
        }

        return ChooseLabel(categories, scores);
    }

    internal static IReadOnlyList<OnnxClassificationCategory> ParseCategories(string json)
    {
        var mapping = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        var categories = new List<OnnxClassificationCategory>();
        foreach (var property in mapping.Properties())
        {
            if (string.IsNullOrWhiteSpace(property.Name)
                || property.Value.Type != JTokenType.String
                || string.IsNullOrWhiteSpace(property.Value.Value<string>()))
                throw new InvalidDataException("Each classification category needs a non-empty label and hypothesis string.");

            categories.Add(new OnnxClassificationCategory
            {
                Label = property.Name,
                Hypothesis = property.Value.Value<string>()!
            });
        }
        if (categories.Count < 2)
            throw new InvalidDataException("At least two classification categories are required.");

        return categories;
    }

    internal static int ReadEntailmentIndex(string config)
    {
        var mapping = JObject.Parse(config)["id2label"] as JObject
            ?? throw new InvalidDataException("NLI config.json must declare id2label.");
        foreach (var property in mapping.Properties())
        {
            if (string.Equals(property.Value.Value<string>(), "entailment", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(property.Name, out var index)
                && index >= 0)
                return index;
        }
        throw new InvalidDataException("NLI config.json must identify the entailment label.");
    }

    internal static string ChooseLabel(IReadOnlyList<OnnxClassificationCategory> categories, IReadOnlyList<float> scores)
    {
        if (categories.Count < 2 || categories.Count != scores.Count || scores.Any(score => !float.IsFinite(score)))
            throw new InvalidDataException("Expected a finite entailment score for every classification category.");

        // The single-label zero-shot decision is the maximum entailment logit across hypotheses.
        var best = 0;
        for (var index = 1; index < scores.Count; index++)
        {
            if (scores[index] > scores[best])
                best = index;
        }
        return categories[best].Label;
    }

    public void Dispose() => _session.Dispose();
}
