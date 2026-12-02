using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

[Display(Name = "ImageCropFlowBlock_DisplayName", Description = "ImageCropFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class ImageCropFlowBlock : ImagePipeFlowBlock
{
    [Display(Name = "ImageCropFlowBlock_Width", Description = "ImageCropFlowBlock_Size_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [Range(1, 16384)]
    public int Width { get; set; } = 256;

    [Display(Name = "ImageCropFlowBlock_Height", Description = "ImageCropFlowBlock_Size_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [Range(1, 16384)]
    public int Height { get; set; } = 256;

    [Display(Name = "ImageCropFlowBlock_Anchor", Description = "ImageCropFlowBlock_Anchor_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    [EnumDataType(typeof(ImageCropAnchor))]
    public ImageCropAnchor Anchor { get; set; } = ImageCropAnchor.Center;

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.crop, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.crop, 32, SKColors.Teal);

    protected override Enum FailureNotification => ImageCropNotifications.CropFailed;

    protected override SKImage ProcessImage(byte[] bytes)
    {
        using var image = ImageProcessing.Decode(bytes);
        return ImageProcessing.Crop(
            image,
            this.Resolve(owner => owner.Width),
            this.Resolve(owner => owner.Height),
            this.Resolve(owner => owner.Anchor));
    }

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(Width));
        properties.Add(nameof(Height));
        properties.Add(nameof(Anchor));
        return properties;
    }

    public enum ImageCropNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Image cropping failed")]
        CropFailed
    }
}
