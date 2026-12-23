using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.TextCompression;

namespace FlowBlox.Core.Models.FlowBlocks.TextOperations;

[Display(Name = "TextCompressionFlowBlock_DisplayName", Description = "TextCompressionFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class TextCompressionFlowBlock : TextCompressionPipeFlowBlockBase
{
    [Range(1, int.MaxValue)]
    [Display(Name = "TextCompressionFlowBlock_MinimumMatchCharacters", Description = "TextCompressionFlowBlock_MinimumMatchCharacters_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    public int MinimumMatchCharacters { get; set; } = LineTextDeduplicator.DefaultMinimumMatchCharacters;

    [Range(0, int.MaxValue)]
    [Display(Name = "TextMatching_MaximumMatchLineLength", Description = "TextMatching_MaximumMatchLineLength_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    public int MaximumMatchLineLength { get; set; } = LineTextDeduplicator.DefaultMaximumMatchLineLength;

    [Display(Name = "TextCompressionFlowBlock_CollapseWhitespace", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public bool CollapseWhitespace { get; set; } = true;

    [Display(Name = "TextCompressionFlowBlock_ReplaceLineBreaks", Description = "TextCompressionFlowBlock_ReplaceLineBreaks_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public bool ReplaceLineBreaks { get; set; } = true;

    public override List<string> GetDisplayableProperties()
    {
        return [.. base.GetDisplayableProperties(), nameof(MinimumMatchCharacters)];
    }

    protected override TextCompressionNotifications FailureNotification => TextCompressionNotifications.CompressionFailed;

    protected override string Transform(string text, CancellationToken cancellationToken)
    {
        var outputOptions = new TextCompressionOutputOptions
        {
            CollapseWhitespace = this.Resolve(block => block.CollapseWhitespace),
            ReplaceLineBreaks = this.Resolve(block => block.ReplaceLineBreaks)
        };
        return LineTextDeduplicator.Compress(
            text,
            this.Resolve(block => block.MinimumMatchCharacters),
            cancellationToken,
            outputOptions,
            this.Resolve(block => block.MaximumMatchLineLength));
    }
}
