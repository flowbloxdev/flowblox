using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.TextCompression;

namespace FlowBlox.Core.Models.Components.Text;

[Display(Name = "LineDeduplicationStrategy_DisplayName", Description = "LineDeduplicationStrategy_Description", ResourceType = typeof(FlowBloxTexts))]
[PluralDisplayName("LineDeduplicationStrategy_DisplayName_Plural", typeof(FlowBloxTexts))]
public sealed class LineDeduplicationStrategy : TextCompressionStrategyBase
{
    [Range(1, int.MaxValue)]
    [Display(Name = "LineDeduplicationStrategy_MinimumMatchCharacters", Description = "LineDeduplicationStrategy_MinimumMatchCharacters_Tooltip", ResourceType = typeof(FlowBloxTexts))]
    public int MinimumMatchCharacters { get; set; } = 160;

    public override List<string> GetDisplayableProperties()
    {
        return [nameof(Name), nameof(MinimumMatchCharacters)];
    }

    public override string Compress(string text, CancellationToken cancellationToken = default)
    {
        return LineTextDeduplicator.Compress(
            text,
            this.Resolve(strategy => strategy.MinimumMatchCharacters),
            cancellationToken);
    }

    public override string Decompress(string text, CancellationToken cancellationToken = default)
    {
        return ReferencedTextFormat.Decompress(text, cancellationToken);
    }
}
