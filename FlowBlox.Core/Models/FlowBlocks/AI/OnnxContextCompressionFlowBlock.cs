using FlowBlox.Core.Util.LocalAI.Master;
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
public sealed class OnnxContextCompressionFlowBlock : OnnxModelFlowBlock
{

    [Required]
    [Display(Name = "OnnxContextCompressionFlowBlock_ModelFolder", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
    public override string ModelFolder { get; set; } = "$Project::InputDirectory/compression-model";

    [Required]
    [Display(Name = "OnnxContextCompressionFlowBlock_Context", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [FlowBloxTextBox(MultiLine = true)]
    public string Context { get; set; }

    [Range(256, 100000)]
    [Display(Name = "OnnxContextCompressionFlowBlock_TargetCharacters", Description = "OnnxContextCompressionFlowBlock_TargetCharacters_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public int TargetCharacters { get; set; } = 2000;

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

    public override List<string> GetDisplayableProperties()
    {
        return [.. base.GetDisplayableProperties(), nameof(ModelFolder)];
    }

    public override void RuntimeStarted(BaseRuntime runtime)
    {
        base.RuntimeStarted(runtime);
        EnsureModelInitialized(runtime);
    }

    private OnnxInferenceRequest CreateRequest(OnnxOperation operation, string context = "")
    {
        return new OnnxInferenceRequest
        {
            ModelKind = OnnxModelKind.ContextCompression,
            Operation = operation,
            Source = Name,
            ModelFolder = this.Resolve(block => block.ModelFolder, required: true),
            Provider = AiExecutionProvider,
            Text = context,
            TargetCharacters = this.Resolve(block => block.TargetCharacters)
        };
    }

    private void EnsureModelInitialized(BaseRuntime runtime)
    {
        OnnxAvailability.EnsureAvailable(this, runtime, CompressionNotifications.PortableUnavailable);
        OnnxInferenceClient.Invoke(runtime, CreateRequest(OnnxOperation.Load));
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
                var text = OnnxInferenceClient.Invoke(runtime, CreateRequest(OnnxOperation.CompressContext, context)).Text;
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
