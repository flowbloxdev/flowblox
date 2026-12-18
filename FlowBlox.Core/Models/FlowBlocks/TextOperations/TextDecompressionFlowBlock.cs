using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Util.TextCompression;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.TextOperations;

[Display(Name = "TextDecompressionFlowBlock_DisplayName", Description = "TextDecompressionFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class TextDecompressionFlowBlock : TextCompressionPipeFlowBlockBase
{
    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_plus_outline, 16, SKColors.SteelBlue);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_plus_outline, 32, SKColors.SteelBlue);

    protected override TextCompressionNotifications FailureNotification => TextCompressionNotifications.DecompressionFailed;

    protected override string Transform(string text, CancellationToken cancellationToken)
    {
        return ReferencedTextFormat.Decompress(text, cancellationToken);
    }
}
