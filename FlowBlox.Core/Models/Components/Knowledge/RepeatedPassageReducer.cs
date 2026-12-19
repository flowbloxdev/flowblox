using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Util.Knowledge;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.Components.Knowledge;

[FlowBloxSpecialExplanation("RepeatedPassageReducer_SpecialExplanation")]
[Display(Name = "RepeatedPassageReducer_DisplayName", Description = "RepeatedPassageReducer_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class RepeatedPassageReducer : ManagedObject
{
    [Range(2, int.MaxValue)]
    [Display(Name = "RepeatedPassageReducer_MinimumSourceCount", Description = "RepeatedPassageReducer_MinimumSourceCount_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    public int MinimumRepeatedSourceCount { get; set; } = RepeatedPassageOptions.DefaultMinimumSourceCount;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MinimumSourceShare", Description = "RepeatedPassageReducer_MinimumSourceShare_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    public double MinimumRepeatedSourceShare { get; set; } = RepeatedPassageOptions.DefaultMinimumSourceShare;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MinimumPassageBudgetShare", Description = "RepeatedPassageReducer_MinimumPassageBudgetShare_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    public double MinimumPassageBudgetShare { get; set; } = RepeatedPassageOptions.DefaultMinimumPassageBudgetShare;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MaximumRemovalScore", Description = "RepeatedPassageReducer_MaximumRemovalScore_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public double MaximumRemovalScore { get; set; } = RepeatedPassageOptions.DefaultMaximumRemovalScore;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MaximumRemovedBudgetShare", Description = "RepeatedPassageReducer_MaximumRemovedBudgetShare_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public double MaximumRemovedBudgetShare { get; set; } = RepeatedPassageOptions.DefaultMaximumRemovedBudgetShare;

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 32, SKColors.Teal);

    internal RepeatedPassageOptions ResolveOptions() => new()
    {
        MinimumSourceCount = this.Resolve(reducer => reducer.MinimumRepeatedSourceCount),
        MinimumSourceShare = this.Resolve(reducer => reducer.MinimumRepeatedSourceShare),
        MinimumPassageBudgetShare = this.Resolve(reducer => reducer.MinimumPassageBudgetShare),
        MaximumRemovalScore = this.Resolve(reducer => reducer.MaximumRemovalScore),
        MaximumRemovedBudgetShare = this.Resolve(reducer => reducer.MaximumRemovedBudgetShare)
    };
}
