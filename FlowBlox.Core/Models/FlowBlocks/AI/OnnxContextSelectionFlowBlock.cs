using FlowBlox.Core.Util.LocalAI.Master;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Components.Knowledge;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Knowledge;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Util.Resources;
using Newtonsoft.Json;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.AI;

[FlowBloxSpecialExplanation("OnnxContextSelectionFlowBlock_SpecialExplanation_TextCompression", Icon = SpecialExplanationIcon.Hint)]
[Display(Name = "OnnxContextSelectionFlowBlock_DisplayName", Description = "OnnxContextSelectionFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class OnnxContextSelectionFlowBlock : OnnxModelFlowBlock
{

    [Required]
    [Display(Name = "OnnxContextSelectionFlowBlock_ModelFolder", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
    public override string ModelFolder { get; set; } = "$Project::InputDirectory/context-selection-model";

    [Required]
    [Display(Name = "OnnxContextSelectionFlowBlock_Prompt", Description = "OnnxContextSelectionFlowBlock_Prompt_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [FlowBloxTextBox(MultiLine = true)]
    public string Prompt { get; set; } = string.Empty;

    [Required]
    [Display(Name = "OnnxContextSelectionFlowBlock_Context", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [FlowBloxTextBox(MultiLine = true)]
    public string Context { get; set; } = string.Empty;

    [Range(256, 100000)]
    [Display(Name = "OnnxContextSelectionFlowBlock_TargetCharacters", Description = "OnnxContextSelectionFlowBlock_TargetCharacters_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public int TargetCharacters { get; set; } = ContextSelectionOptions.DefaultTargetCharacters;

    [Range(256, 8192)]
    [Display(Name = "OnnxContextSelectionFlowBlock_ContextWindowTokens", Description = "OnnxContextSelectionFlowBlock_ContextWindowTokens_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public int ContextWindowTokens { get; set; } = ContextSelectionOptions.DefaultContextWindowTokens;

    [Display(Name = "OnnxContextSelectionFlowBlock_SourceSeparator", Description = "OnnxContextSelectionFlowBlock_SourceSeparator_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 5)]
    [FlowBloxTextBox(MultiLine = true)]
    public string SourceSeparator { get; set; } = string.Empty;

    [Range(0, 20)]
    [Display(Name = "OnnxContextSelectionFlowBlock_SourceHeaderLines", Description = "OnnxContextSelectionFlowBlock_SourceHeaderLines_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 6)]
    public int SourceHeaderLines { get; set; }

    [Range(0d, 1d)]
    [Display(Name = "OnnxContextSelectionFlowBlock_MinimumScore", Description = "OnnxContextSelectionFlowBlock_MinimumScore_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 7)]
    public double? MinimumScore { get; set; }

    [JsonIgnore]
    [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
    [Display(Name = "OnnxRuntimeGenAIFlowBlock_AiExecutionProvider", ResourceType = typeof(FlowBloxTexts), Order = 8)]
    public AiExecutionProviders AiExecutionProvider => OnnxExecutionProviderSettings.Current;

    [Display(Name = "OnnxContextSelectionFlowBlock_SelectionStrategy", Description = "OnnxContextSelectionFlowBlock_SelectionStrategy_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 9)]
    public ContextSelectionStrategy SelectionStrategy { get; set; } = ContextSelectionStrategy.SourceCoverage;

    [Display(Name = "OnnxContextSelectionFlowBlock_PassageReducer", Description = "OnnxContextSelectionFlowBlock_PassageReducer_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 10)]
    [FlowBloxAssociation]
    [FlowBloxItemsSource(Method = nameof(GetPassageReducers), DisplayMember = nameof(Name))]
    public RepeatedPassageReducer? PassageReducer { get; set; }

    public IEnumerable<RepeatedPassageReducer> GetPassageReducers() =>
        FlowBloxRegistryProvider.GetRegistry().GetManagedObjects<RepeatedPassageReducer>();

    public override string DefaultResultFieldName => "Text";
    public override FlowBlockCategory GetCategory() => FlowBlockCategory.AI;
    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;
    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_search_outline, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_search_outline, 32, SKColors.Teal);
    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(SelectionNotifications)];

    public override List<string> GetDisplayableProperties()
    {
        return [.. base.GetDisplayableProperties(), nameof(ModelFolder), nameof(TargetCharacters), nameof(SelectionStrategy)];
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
                var options = new ContextSelectionOptions
                {
                    Strategy = this.Resolve(block => block.SelectionStrategy),
                    TargetCharacters = this.Resolve(block => block.TargetCharacters),
                    ContextWindowTokens = this.Resolve(block => block.ContextWindowTokens),
                    SourceSeparator = this.Resolve(block => block.SourceSeparator),
                    SourceHeaderLines = this.Resolve(block => block.SourceHeaderLines),
                    MinimumScore = this.Resolve(block => block.MinimumScore),
                    RepeatedPassages = PassageReducer?.ResolveOptions()
                };
                if (context.Length <= options.TargetCharacters && !options.MinimumScore.HasValue)
                {
                    runtime.Report($"ONNX context selection bypassed: {context.Length} characters fit the selection budget.");
                    GenerateResult(runtime, context);
                    return;
                }

                var selection = OnnxInferenceClient.Invoke(runtime, new OnnxInferenceRequest
                {
                    ModelKind = OnnxModelKind.ContextSelection,
                    Operation = OnnxOperation.SelectContext,
                    Source = Name,
                    ModelFolder = this.Resolve(block => block.ModelFolder, required: true),
                    Provider = AiExecutionProvider,
                    Text = context,
                    Prompt = this.Resolve(block => block.Prompt, required: true),
                    Selection = options
                }).Selection ?? throw new InvalidDataException("The ONNX master returned no context selection.");
                runtime.Report($"ONNX context selection: {context.Length} -> {selection.Text.Length} characters; "
                    + $"{selection.PassingCandidateCount}/{selection.CandidateCount} windows passed the score filter "
                    + $"with {selection.EvaluatedWindowCount + selection.RepeatedPassageEvaluationCount} model evaluations "
                    + $"and {selection.ReusedScoreCount} reused scores "
                    + $"in {timer.Elapsed.TotalMilliseconds:F0} ms.");
                GenerateResult(runtime, selection.Text);
            }
            catch (ExecutionEnvironmentPrerequisiteException)
            {
                throw;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                runtime.GetCancellationToken().ThrowIfCancellationRequested();
                runtime.Report("Context selection failed; retaining the original excerpt.", FlowBloxLogLevel.Warning, exception);
                CreateNotification(runtime, SelectionNotifications.OriginalContextRetained, exception);
                GenerateResult(runtime, context);
            }
        });
    }


    public enum SelectionNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Warning)]
        [Display(Name = "Original context retained")]
        OriginalContextRetained
    }
}
