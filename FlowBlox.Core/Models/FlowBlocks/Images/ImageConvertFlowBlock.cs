using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

[Display(Name = "ImageConvertFlowBlock_DisplayName", Description = "ImageConvertFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class ImageConvertFlowBlock : ImagePipeFlowBlock
{
    [Display(Name = "ImageConvertFlowBlock_SvgWidth", Description = "ImageConvertFlowBlock_SvgSize_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [Range(0, 16384)]
    public int SvgWidth { get; set; }

    [Display(Name = "ImageConvertFlowBlock_SvgHeight", Description = "ImageConvertFlowBlock_SvgSize_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [Range(0, 16384)]
    public int SvgHeight { get; set; }

    [Display(Name = "ImageConvertFlowBlock_SvgColor", Description = "ImageConvertFlowBlock_SvgColor_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    [RegularExpression(@"#[0-9a-fA-F]{6}")]
    public string SvgColor { get; set; } = string.Empty;

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.image_sync, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.image_sync, 32, SKColors.Teal);

    protected override Enum FailureNotification => ImageConvertNotifications.ConversionFailed;

    protected override SKImage ProcessImage(byte[] bytes) => ImageProcessing.Decode(
        bytes,
        this.Resolve(owner => owner.SvgWidth),
        this.Resolve(owner => owner.SvgHeight),
        this.Resolve(owner => owner.SvgColor));

    public enum ImageConvertNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Image conversion failed")]
        ConversionFailed
    }
}
