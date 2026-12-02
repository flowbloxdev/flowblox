using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

public enum ImageCropAnchor
{
    [Display(Name = "ImageCropAnchor_Center", ResourceType = typeof(FlowBloxTexts))]
    Center,
    [Display(Name = "ImageCropAnchor_TopLeft", ResourceType = typeof(FlowBloxTexts))]
    TopLeft,
    [Display(Name = "ImageCropAnchor_Top", ResourceType = typeof(FlowBloxTexts))]
    Top,
    [Display(Name = "ImageCropAnchor_TopRight", ResourceType = typeof(FlowBloxTexts))]
    TopRight,
    [Display(Name = "ImageCropAnchor_Left", ResourceType = typeof(FlowBloxTexts))]
    Left,
    [Display(Name = "ImageCropAnchor_Right", ResourceType = typeof(FlowBloxTexts))]
    Right,
    [Display(Name = "ImageCropAnchor_BottomLeft", ResourceType = typeof(FlowBloxTexts))]
    BottomLeft,
    [Display(Name = "ImageCropAnchor_Bottom", ResourceType = typeof(FlowBloxTexts))]
    Bottom,
    [Display(Name = "ImageCropAnchor_BottomRight", ResourceType = typeof(FlowBloxTexts))]
    BottomRight
}
