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

[Display(Name = "OnnxContextSelectionFlowBlock_DisplayName", Description = "OnnxContextSelectionFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class OnnxContextSelectionFlowBlock : BaseSingleResultFlowBlock
{
    private OnnxContextSelector? _selector;
    private static readonly FlowBloxRuntimeModelCache<OnnxContextSelector> ModelCache = new();
    private string? _resolvedModelFolder;

    [Required]
    [Display(Name = "OnnxContextSelectionFlowBlock_ModelFolder", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
    public string ModelFolder { get; set; } = "$Project::InputDirectory/context-selection-model";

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
    public int TargetCharacters { get; set; } = 16000;

    [Range(256, 8192)]
    [Display(Name = "OnnxContextSelectionFlowBlock_ContextWindowTokens", Description = "OnnxContextSelectionFlowBlock_ContextWindowTokens_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public int ContextWindowTokens { get; set; } = 1024;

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

    public override string DefaultResultFieldName => "Text";
    public override FlowBlockCategory GetCategory() => FlowBlockCategory.AI;
    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;
    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_search_outline, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_search_outline, 32, SKColors.Teal);
    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(SelectionNotifications)];

    public override List<string> GetDisplayableProperties()
    {
        return [.. base.GetDisplayableProperties(), nameof(ModelFolder)];
    }

    private void EnsureModelInitialized(BaseRuntime runtime)
    {
        var folder = this.Resolve(block => block.ModelFolder, required: true);
        try
        {
            FlowBloxOnnxRuntimeLoader.Instance.EnsureLoaded(AiExecutionProvider, runtime);
            _selector = ModelCache.Open(runtime, folder, () => new OnnxContextSelector(folder, AiExecutionProvider), out var alreadyOpen);
            _resolvedModelFolder = folder;
            if (!alreadyOpen)
                runtime.Report($"Loaded ONNX context selector for this runtime: {folder}");
        }
        catch (Exception exception)
        {
            throw new ExecutionEnvironmentPrerequisiteException("ONNX context selection", typeof(OnnxContextSelectionFlowBlock), folder, exception);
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
                var options = new ContextSelectionOptions
                {
                    TargetCharacters = this.Resolve(block => block.TargetCharacters),
                    ContextWindowTokens = this.Resolve(block => block.ContextWindowTokens),
                    SourceSeparator = this.Resolve(block => block.SourceSeparator),
                    SourceHeaderLines = this.Resolve(block => block.SourceHeaderLines),
                    MinimumScore = this.Resolve(block => block.MinimumScore)
                };
                if (context.Length <= options.TargetCharacters && !options.MinimumScore.HasValue)
                {
                    runtime.Report($"ONNX context selection bypassed: {context.Length} characters fit the selection budget.");
                    GenerateResult(runtime, context);
                    return;
                }

                ContextSelectionResult selection;
                using (ModelCache.Enter(runtime))
                {
                    EnsureModelInitialized(runtime);
                    selection = _selector!.Select(
                        context,
                        this.Resolve(block => block.Prompt, required: true),
                        options,
                        runtime.GetCancellationToken());
                }
                runtime.Report($"ONNX context selection: {context.Length} -> {selection.Text.Length} characters; "
                    + $"{selection.PassingCandidateCount}/{selection.CandidateCount} windows passed the score filter "
                    + $"with {selection.EvaluatedWindowCount} model evaluations and {selection.CandidateCount - selection.EvaluatedWindowCount} reused scores "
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

    public override void RuntimeFinished(BaseRuntime runtime)
    {
        if (_resolvedModelFolder != null)
            ModelCache.Close(runtime, _resolvedModelFolder);
        _selector = null;
        _resolvedModelFolder = null;
        base.RuntimeFinished(runtime);
    }

    public enum SelectionNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Warning)]
        [Display(Name = "Original context retained")]
        OriginalContextRetained
    }
}
