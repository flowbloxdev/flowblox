using System.Diagnostics;
using System.Text;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.AI.TokenSelector;
using Microsoft.ML.OnnxRuntimeGenAI;
using GenAITokenizer = Microsoft.ML.OnnxRuntimeGenAI.Tokenizer;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxGenerationModel : IDisposable
{
    private readonly AiExecutionProviders _provider;
    private readonly Model _model;
    private readonly GenAITokenizer _tokenizer;

    internal OnnxGenerationModel(string folder, AiExecutionProviders provider)
    {
        _provider = provider;
        var nativeProvider = provider switch
        {
            AiExecutionProviders.CUDA => "cuda",
            AiExecutionProviders.DirectML => "dml",
            AiExecutionProviders.OpenVINO => "OpenVINO",
            _ => null
        };
        if (nativeProvider != null)
        {
            using var config = new Config(folder);
            config.ClearProviders();
            config.AppendProvider(nativeProvider);
            if (provider == AiExecutionProviders.OpenVINO)
            {
                config.SetProviderOption(nativeProvider, "device_type", "GPU");
                var cacheDirectory = OpenVinoCacheSettings.GetDirectory();
                if (cacheDirectory != null)
                {
                    // The bundled GenAI binding passes simple provider values through its JSON config.
                    config.SetProviderOption(nativeProvider, "cache_dir", cacheDirectory.Replace('\\', '/'));
                }
            }

            _model = new Model(config);
        }
        else
        {
            _model = new Model(folder);
        }
        try
        {
            _tokenizer = new GenAITokenizer(_model);
        }
        catch
        {
            _model.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _tokenizer.Dispose();
        _model.Dispose();
    }

    private void AppendPromptTokens(OnnxInferenceContext context, Generator generator, Sequences sequences)
    {
        var cancellationToken = context.CancellationToken;
        if (_provider != AiExecutionProviders.CPU || sequences.NumSequences != 1)
        {
            generator.AppendTokenSequences(sequences);
            return;
        }

        var chunkSize = GetPrefillChunkSize(OptionsConstants.AIOnnxCpuPrefillChunkSize);
        if (chunkSize == 0)
        {
            generator.AppendTokenSequences(sequences);
            return;
        }

        var tokens = sequences[0];
        var offset = 0;
        while (offset < tokens.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(chunkSize, tokens.Length - offset);
            generator.AppendTokens(tokens.Slice(offset, count));
            offset += count;
            if (tokens.Length > chunkSize)
                context.Report($"ONNX GenAI prefill progress: {offset}/{tokens.Length} tokens.");
        }
    }

    internal string Generate(OnnxInferenceRequest request, OnnxInferenceContext context)
    {

        var prompt = request.Prompt;
        var maxNewTokens = request.Generation.MaxNewTokens;
        using var stream = _tokenizer.CreateStream();

        // Encode -> Sequences
        using var inputSeq = _tokenizer.Encode(prompt);
        if (inputSeq == null || inputSeq.NumSequences <= 0)
            return string.Empty;

        // Try to get prompt length
        int promptLen = 0;
        try
        {
            var promptTokens = inputSeq[0];
            promptLen = promptTokens.Length;
        }
        catch
        {
            // Some bindings expose sequence differently
            // Keep promptLen=0 and use fallback below
            promptLen = 0;
        }

        var cancellationToken = context.CancellationToken;
        context.Report($"ONNX GenAI prompt: {promptLen} tokens; output limit: {maxNewTokens} tokens.");
        using var genParams = new GeneratorParams(_model);

        // max_length = prompt + newTokens
        // If promptLen is unknown, use a safe cap
        int maxLength = (promptLen > 0)
            ? (promptLen + Math.Max(0, maxNewTokens))
            : Math.Max(256, maxNewTokens + 2048);

        genParams.SetSearchOption("max_length", (double)maxLength);

        if (inputSeq.NumSequences == 1)
            ApplyNativePrefill(genParams, context, promptLen);

        ApplySearchOptions(genParams, request.Generation);

        using var generator = new Generator(_model, genParams);

        var executionTimer = Stopwatch.StartNew();
        context.Report($"ONNX GenAI prefill started: {promptLen} tokens.");
        cancellationToken.ThrowIfCancellationRequested();
        AppendPromptTokens(context, generator, inputSeq);
        cancellationToken.ThrowIfCancellationRequested();
        var prefillTime = executionTimer.Elapsed;
        context.Report($"ONNX GenAI prefill completed in {prefillTime.TotalSeconds:F2} s.");

        var sb = new StringBuilder(capacity: Math.Max(256, maxNewTokens * 4));

        // We decode only newly generated tokens (skip prompt tokens)
        int lastEmittedLen = 0;
        var generatedTokens = 0;
        while (!generator.IsDone())
        {
            cancellationToken.ThrowIfCancellationRequested();
            generator.GenerateNextToken();

            var seq = generator.GetSequence(0);
            if (seq == null || seq.Length == 0)
                continue;

            // First time: if promptLen is 0 (unknown), assume entire first seq is prompt+first gen token.
            // We still avoid duplicating by tracking lastEmittedLen.
            int start = Math.Max(promptLen, lastEmittedLen);

            if (seq.Length <= start)
            {
                lastEmittedLen = seq.Length;
                continue;
            }

            for (int i = start; i < seq.Length; i++)
            {
                int token = seq[i];
                sb.Append(stream.Decode(token));
            }

            lastEmittedLen = seq.Length;
            generatedTokens = Math.Max(0, seq.Length - promptLen);
            if (generatedTokens > 0 && generatedTokens % 64 == 0)
                context.Report($"ONNX GenAI generation progress: {generatedTokens} tokens in {(executionTimer.Elapsed - prefillTime).TotalSeconds:F2} s.");

            // hard stop: if user sets MaxNewTokens and generator doesn't early-stop
            if (maxNewTokens > 0 && promptLen > 0)
            {
                int generatedSoFar = Math.Max(0, seq.Length - promptLen);
                if (generatedSoFar >= maxNewTokens)
                    break;
            }
        }

        context.Report($"ONNX GenAI generation completed: {generatedTokens} tokens; total {executionTimer.Elapsed.TotalSeconds:F2} s; "
            + $"prefill {prefillTime.TotalSeconds:F2} s; output limit reached: {maxNewTokens > 0 && generatedTokens >= maxNewTokens}.");
        return sb.ToString();
    }

    private void ApplyNativePrefill(GeneratorParams parameters, OnnxInferenceContext context, int promptLength)
    {
        var optionKey = _provider switch
        {
            AiExecutionProviders.DirectML => OptionsConstants.AIOnnxDirectMlPrefillChunkSize,
            AiExecutionProviders.CUDA => OptionsConstants.AIOnnxCudaPrefillChunkSize,
            AiExecutionProviders.OpenVINO => OptionsConstants.AIOnnxOpenVinoPrefillChunkSize,
            _ => null
        };
        if (optionKey == null)
            return;

        // Keep GPU prefill within one append so GenAI manages the KV cache across chunks.
        var chunkSize = GetPrefillChunkSize(optionKey);
        parameters.SetSearchOption("chunk_size", (double)chunkSize);
        if (chunkSize > 0 && promptLength > chunkSize)
            context.Report($"ONNX GenAI {_provider} prefill configured with {chunkSize}-token chunks.");
    }

    private static int GetPrefillChunkSize(string optionKey)
    {
        var configured = FlowBloxOptions.GetOptionInstance().GetOption(optionKey)?.Value;
        return int.TryParse(configured, out var value) && value >= 0
            ? value
            : FlowBloxOptions.DefaultOnnxPrefillChunkSize;
    }

    private static void ApplySearchOptions(GeneratorParams genParams, OnnxGenerationOptions options)
    {
        // - If Temperature <= 0 or strategy is ArgMax => deterministic
        // - Else sampling with top_k/top_p/temperature
        bool deterministic =
            options.TokenSelectionStrategy == TokenSelectionStrategy.ArgMax ||
            options.Temperature <= 0.0f;

        if (deterministic)
        {
            genParams.SetSearchOption("do_sample", false);
            genParams.SetSearchOption("top_k", 1.0);
            genParams.SetSearchOption("top_p", 1.0);
            genParams.SetSearchOption("temperature", 0.0);
            return;
        }

        genParams.SetSearchOption("do_sample", true);
        genParams.SetSearchOption("top_k", (double)Math.Max(1, options.TopK));
        genParams.SetSearchOption("top_p", (double)Math.Clamp(options.TopP, 0.0f, 1.0f));
        genParams.SetSearchOption("temperature", (double)Math.Max(0.0f, options.Temperature));
    }


}
