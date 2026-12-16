using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.Components.Text;

[Display(Name = "TextCompressionStrategyBase_DisplayName", ResourceType = typeof(FlowBloxTexts))]
[PluralDisplayName("TextCompressionStrategyBase_DisplayName_Plural", typeof(FlowBloxTexts))]
public abstract class TextCompressionStrategyBase : ManagedObject
{
    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 16, SKColors.SteelBlue);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 32, SKColors.SteelBlue);

    public abstract string Compress(string text, CancellationToken cancellationToken = default);

    public abstract string Decompress(string text, CancellationToken cancellationToken = default);
}
