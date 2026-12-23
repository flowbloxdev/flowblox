using FlowBlox.Core.Util.LocalAI.Master;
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
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.Components.Knowledge.Embeddings;

[Display(Name = "OnnxTextEmbeddingProvider_DisplayName", Description = "OnnxTextEmbeddingProvider_Description", ResourceType = typeof(FlowBloxTexts))]
[PluralDisplayName(nameof(FlowBloxTexts.OnnxTextEmbeddingProvider_DisplayName), typeof(FlowBloxTexts))]
public sealed class OnnxTextEmbeddingProvider : TextEmbeddingProviderBase
{
    private readonly object _sync = new();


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
            _runtime = null;
        base.RuntimeFinished(runtime);
    }

    public override string GetProfile()
    {
        lock (_sync)
            return Invoke(OnnxOperation.EmbeddingProfile).Text;
    }

    public override IReadOnlyList<string> SplitText(string content, int size, int overlap)
    {
        lock (_sync)
        {
            var request = CreateRequest(OnnxOperation.SplitText);
            request.Text = content;
            request.ChunkSize = size;
            request.ChunkOverlap = overlap;
            return OnnxInferenceClient.Invoke(GetRuntime(), request).Texts;
        }
    }

    public override Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (texts.Count == 0)
                return Task.FromResult<IReadOnlyList<float[]>>([]);
            var runtime = GetRuntime();
            var request = CreateRequest(OnnxOperation.Embed);
            request.Texts = texts.ToArray();
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, runtime.GetCancellationToken());
            var result = OnnxInferenceClient.InvokeAsync(OnnxInferenceClient.GetConnection(runtime), runtime, request, linked.Token)
                .GetAwaiter().GetResult();
            return Task.FromResult<IReadOnlyList<float[]>>(result.Vectors);
        }
    }

    private OnnxInferenceRequest CreateRequest(OnnxOperation operation)
    {
        OnnxAvailability.EnsureAvailable();
        OnnxInferenceClient.EnsureProviderConfigured(OnnxModelKind.Embedding);
        return new OnnxInferenceRequest
        {
            ModelKind = OnnxModelKind.Embedding,
            Operation = operation,
            Source = Name,
            ModelFolder = Path.GetFullPath(this.Resolve(provider => provider.ModelFolder, required: true)),
            Provider = AiExecutionProvider
        };
    }

    private OnnxInferenceResult Invoke(OnnxOperation operation) =>
        OnnxInferenceClient.Invoke(GetRuntime(), CreateRequest(operation));

    private BaseRuntime GetRuntime() => _runtime ?? throw new InvalidOperationException("Start the runtime before using local ONNX embeddings.");
}
