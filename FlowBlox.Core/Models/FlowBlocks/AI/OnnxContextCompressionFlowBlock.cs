using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Knowledge;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Util.Resources;
using Newtonsoft.Json;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.AI;

[Display(Name = "OnnxContextCompressionFlowBlock_DisplayName", Description = "OnnxContextCompressionFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class OnnxContextCompressionFlowBlock : BaseSingleResultFlowBlock
{
    private OnnxKnowledgeCompressor? _compressor;
    private static readonly FlowBloxRuntimeModelCache<OnnxKnowledgeCompressor> ModelCache = new();
    private string? _resolvedModelFolder;

    [Required]
    [Display(Name = "OnnxContextCompressionFlowBlock_ModelFolder", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
    public string ModelFolder { get; set; } = "$Project::InputDirectory/compression-model";

    [Required]
    [Display(Name = "OnnxContextCompressionFlowBlock_Question", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    public string Question { get; set; }

    [Required]
    [Display(Name = "OnnxContextCompressionFlowBlock_Context", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [FlowBloxTextBox(MultiLine = true)]
    public string Context { get; set; }

    [Range(256, 100000)]
    [Display(Name = "OnnxContextCompressionFlowBlock_TargetCharacters", Description = "OnnxContextCompressionFlowBlock_TargetCharacters_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public int TargetCharacters { get; set; } = 2000;

    [Display(Name = "OnnxContextCompressionFlowBlock_SelectTechnicalSections", Description = "OnnxContextCompressionFlowBlock_SelectTechnicalSections_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public bool SelectTechnicalSections { get; set; } = true;

    [JsonIgnore]
    [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
    [Display(Name = "OnnxRuntimeGenAIFlowBlock_AiExecutionProvider", ResourceType = typeof(FlowBloxTexts), Order = 5)]
    public AiExecutionProviders AiExecutionProvider => OnnxExecutionProviderSettings.Current;

    public override string DefaultResultFieldName => "Text";
    public override FlowBlockCategory GetCategory() => FlowBlockCategory.AI;
    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;
    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 32, SKColors.Teal);
    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(CompressionNotifications)];

    public override void RuntimeStarted(BaseRuntime runtime)
    {
        base.RuntimeStarted(runtime);
        EnsureModelInitialized(runtime);
    }

    private void EnsureModelInitialized(BaseRuntime runtime)
    {
        OnnxAvailability.EnsureAvailable(this, runtime, CompressionNotifications.PortableUnavailable);

        var folder = this.Resolve(block => block.ModelFolder, required: true);
        try
        {
            FlowBloxOnnxRuntimeLoader.Instance.EnsureLoaded(AiExecutionProvider, runtime);
            _compressor = ModelCache.Open(runtime, folder, () => new OnnxKnowledgeCompressor(folder, AiExecutionProvider), out var alreadyOpen);
            _resolvedModelFolder = folder;
            if (!alreadyOpen)
                runtime.Report($"Loaded ONNX context compressor for this runtime: {folder}");
        }
        catch (Exception exception)
        {
            throw new ExecutionEnvironmentPrerequisiteException("ONNX context compression", typeof(OnnxContextCompressionFlowBlock), folder, exception);
        }
    }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            var context = this.Resolve(block => block.Context);
            if (string.IsNullOrWhiteSpace(context))
            {
                GenerateResult(runtime);
                return;
            }

            try
            {
                var timer = Stopwatch.StartNew();
                string text;
                using (ModelCache.Enter(runtime))
                {
                    EnsureModelInitialized(runtime);
                    text = _compressor!.Compress(
                        context,
                        this.Resolve(block => block.Question, required: true),
                        this.Resolve(block => block.TargetCharacters),
                        runtime.GetCancellationToken(),
                        this.Resolve(block => block.SelectTechnicalSections));
                }
                runtime.Report($"ONNX context compression: {context.Length} -> {text.Length} characters in {timer.Elapsed.TotalMilliseconds:F0} ms.");
                GenerateResult(runtime, text);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                runtime.GetCancellationToken().ThrowIfCancellationRequested();
                ReportNotificationDetails(runtime, CompressionNotifications.OriginalContextRetained,
                    "Context compression failed; retaining the original excerpt.", exception);
                CreateNotification(runtime, CompressionNotifications.OriginalContextRetained, exception, report: false);
                GenerateResult(runtime, context);
            }
        });
    }

    public override void RuntimeFinished(BaseRuntime runtime)
    {
        if (_resolvedModelFolder != null)
            ModelCache.Close(runtime, _resolvedModelFolder);
        _compressor = null;
        _resolvedModelFolder = null;
        base.RuntimeFinished(runtime);
    }

    public enum CompressionNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Warning)]
        [Display(Name = "Original context retained")]
        OriginalContextRetained,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "ONNX unavailable in portable")]
        PortableUnavailable
    }
}
