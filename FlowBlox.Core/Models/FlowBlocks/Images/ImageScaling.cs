using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

public enum ImageScaling
{
    [Display(Name = "ImageScaling_NearestNeighbor", ResourceType = typeof(FlowBloxTexts))]
    NearestNeighbor,

    [Display(Name = "ImageScaling_Bilinear", ResourceType = typeof(FlowBloxTexts))]
    Bilinear,

    [Display(Name = "ImageScaling_Bicubic", ResourceType = typeof(FlowBloxTexts))]
    Bicubic
}
