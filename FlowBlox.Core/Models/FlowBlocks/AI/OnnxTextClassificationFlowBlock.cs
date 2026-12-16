using FlowBlox.Core.Util.LocalAI.Master;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Util.Resources;
using Newtonsoft.Json;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.AI;

[Display(Name = "OnnxTextClassificationFlowBlock_DisplayName", Description = "OnnxTextClassificationFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class OnnxTextClassificationFlowBlock : OnnxModelFlowBlock
{

    [Required]
    [Display(Name = "OnnxTextClassificationFlowBlock_ModelFolder", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
    public override string ModelFolder { get; set; } = "$Project::InputDirectory/text-classification-model";

    [Required]
    [Display(Name = "OnnxTextClassificationFlowBlock_Text", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [FlowBloxTextBox(MultiLine = true)]
    public string Text { get; set; } = string.Empty;

    [Required]
    [Display(Name = "OnnxTextClassificationFlowBlock_Categories", Description = "OnnxTextClassificationFlowBlock_Categories_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [FlowBloxTextBox(IsCodingMode = true, MultiLine = true)]
    public string Categories { get; set; } = string.Empty;

    [Range(16, 8192)]
    [Display(Name = "OnnxTextClassificationFlowBlock_MaximumTokens", Description = "OnnxTextClassificationFlowBlock_MaximumTokens_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public int MaximumTokens { get; set; } = 512;

    [JsonIgnore]
    [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
    [Display(Name = "OnnxRuntimeGenAIFlowBlock_AiExecutionProvider", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public AiExecutionProviders AiExecutionProvider => OnnxExecutionProviderSettings.Current;

    public override string DefaultResultFieldName => "Label";
    public override FlowBlockCategory GetCategory() => FlowBlockCategory.AI;
    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;
    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.tag_text_outline, 16, SKColors.CadetBlue);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.tag_text_outline, 32, SKColors.CadetBlue);
    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(ClassificationNotifications)];

    public override List<string> GetDisplayableProperties() => [.. base.GetDisplayableProperties(), nameof(ModelFolder)];

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            try
            {
                OnnxTextClassifier.ParseCategories(this.Resolve(block => block.Categories, required: true));
                var text = this.Resolve(block => block.Text, required: true);
                var folder = this.Resolve(block => block.ModelFolder, required: true);
                var label = OnnxInferenceClient.Invoke(runtime, new OnnxInferenceRequest
                {
                    ModelKind = OnnxModelKind.TextClassification,
                    Operation = OnnxOperation.Classify,
                    Source = Name,
                    ModelFolder = folder,
                    Provider = AiExecutionProvider,
                    Text = text,
                    Categories = this.Resolve(block => block.Categories, required: true),
                    MaximumTokens = this.Resolve(block => block.MaximumTokens)
                }).Text;
                GenerateResult(runtime, label);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                runtime.GetCancellationToken().ThrowIfCancellationRequested();
                CreateNotification(runtime, ClassificationNotifications.ClassificationFailed, exception, report: false);
                ReportNotificationDetails(runtime, ClassificationNotifications.ClassificationFailed, "ONNX text classification failed.", exception);
                GenerateResult(runtime);
            }
        });
    }


    public enum ClassificationNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Classification failed")]
        ClassificationFailed
    }
}
