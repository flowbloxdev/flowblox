using Newtonsoft.Json;
using FlowBlox.Core.Util.LocalAI;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Knowledge;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.Components.Knowledge;

[Display(Name = "OnnxTextEmbeddingProvider_DisplayName", Description = "OnnxTextEmbeddingProvider_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class OnnxTextEmbeddingProvider : TextEmbeddingProviderBase
{
    private readonly object _sync = new();
    private static readonly FlowBloxRuntimeModelCache<OnnxEmbeddingModel> ModelCache = new();
    private string? _resolvedModelFolder;
    private BaseRuntime _runtime;

    [Required]
    [Display(Name = "OnnxTextEmbeddingProvider_ModelFolder", Description = "OnnxTextEmbeddingProvider_ModelFolder_Tooltip", ResourceType = typeof(FlowBloxTexts))]
    [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
    public string ModelFolder { get; set; } = "$Project::InputDirectory/embedding-model";

    [Display(Name = "OnnxRuntimeGenAIFlowBlock_AiExecutionProvider", Description = "OnnxRuntimeGenAIFlowBlock_AiExecutionProvider_Tooltip", ResourceType = typeof(FlowBloxTexts))]
    [JsonIgnore]
    [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
    public AiExecutionProviders AiExecutionProvider => OnnxExecutionProviderSettings.Current;

    public override void OnAfterLoad()
    {
        base.OnAfterLoad();
        PropertySelectedFieldMap.Remove(nameof(AiExecutionProvider));
    }

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.vector_polyline, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.vector_polyline, 32, SKColors.Teal);
    public override List<string> GetDisplayableProperties() => [nameof(Name), nameof(ModelFolder)];

    public override void RuntimeStarted(BaseRuntime runtime)
    {
        base.RuntimeStarted(runtime);
        _runtime = runtime;
    }

    public override void RuntimeFinished(BaseRuntime runtime)
    {
        lock (_sync)
        {
            if (_resolvedModelFolder != null)
                ModelCache.Close(runtime, _resolvedModelFolder);
            _resolvedModelFolder = null;
            _runtime = null;
        }
        base.RuntimeFinished(runtime);
    }

    public override string GetProfile()
    {
        lock (_sync)
        {
            using var access = ModelCache.Enter(GetRuntime());
            return GetModel().Profile;
        }
    }

    public override IReadOnlyList<string> SplitText(string content, int size, int overlap)
    {
        lock (_sync)
        {
            using var access = ModelCache.Enter(GetRuntime());
            return GetModel().SplitText(content, size, overlap);
        }
    }

    public override Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (texts.Count == 0)
                return Task.FromResult<IReadOnlyList<float[]>>([]);

            using var access = ModelCache.Enter(GetRuntime());
            var model = GetModel();
            var vectors = new List<float[]>(texts.Count);
            foreach (var text in texts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                vectors.Add(model.Embed(text, cancellationToken));
            }
            return Task.FromResult<IReadOnlyList<float[]>>(vectors);
        }
    }

    private OnnxEmbeddingModel GetModel()
    {
        OnnxAvailability.EnsureAvailable();

        var modelFolder = this.Resolve(provider => provider.ModelFolder, required: true);
        if (_runtime == null)
            throw new InvalidOperationException("Start the runtime before using local ONNX embeddings.");

        try
        {
            var provider = AiExecutionProvider;
            OnnxEmbeddingModel.ValidateFiles(modelFolder, provider);
            FlowBloxOnnxRuntimeLoader.Instance.EnsureLoaded(provider, _runtime);
            var model = ModelCache.Open(_runtime, modelFolder, () => new OnnxEmbeddingModel(modelFolder, provider), out var alreadyOpen);
            _resolvedModelFolder = modelFolder;
            if (!alreadyOpen)
                _runtime.Report($"Loaded local ONNX embedding model for this runtime: {modelFolder}");
            return model;
        }
        catch (Exception exception)
        {
            throw new ExecutionEnvironmentPrerequisiteException(
                "ONNX text embeddings", typeof(VectorStore), modelFolder, exception);
        }
    }

    private BaseRuntime GetRuntime() => _runtime ?? throw new InvalidOperationException("Start the runtime before using local ONNX embeddings.");
}
