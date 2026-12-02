using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

[Display(Name = "ImageResizeFlowBlock_DisplayName", Description = "ImageResizeFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class ImageResizeFlowBlock : ImagePipeFlowBlock
{
    [Display(Name = "ImageResizeFlowBlock_Width", Description = "ImageResizeFlowBlock_Size_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [Range(0, 16384)]
    public int Width { get; set; }

    [Display(Name = "ImageResizeFlowBlock_Height", Description = "ImageResizeFlowBlock_Size_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [Range(0, 16384)]
    public int Height { get; set; }

    [Display(Name = "ImageResizeFlowBlock_KeepRatio", Description = "ImageResizeFlowBlock_KeepRatio_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public bool KeepRatio { get; set; } = true;

    [Display(Name = "ImageResizeFlowBlock_ScalePercent", Description = "ImageResizeFlowBlock_ScalePercent_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    [Range(0.01, 10000)]
    public double ScalePercent { get; set; } = 100;

    [Display(Name = "ImageResizeFlowBlock_Scaling", Description = "ImageResizeFlowBlock_Scaling_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 5)]
    [EnumDataType(typeof(ImageScaling))]
    public ImageScaling Scaling { get; set; } = ImageScaling.Bicubic;

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.image_size_select_large, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.image_size_select_large, 32, SKColors.Teal);

    protected override Enum FailureNotification => ImageResizeNotifications.ResizeFailed;

    protected override SKImage ProcessImage(byte[] bytes)
    {
        using var image = ImageProcessing.Decode(bytes);
        return ImageProcessing.Resize(
            image,
            this.Resolve(owner => owner.Width),
            this.Resolve(owner => owner.Height),
            this.Resolve(owner => owner.KeepRatio),
            this.Resolve(owner => owner.ScalePercent),
            this.Resolve(owner => owner.Scaling));
    }

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(Width));
        properties.Add(nameof(Height));
        properties.Add(nameof(ScalePercent));
        return properties;
    }

    public enum ImageResizeNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Image resizing failed")]
        ResizeFailed
    }
}
