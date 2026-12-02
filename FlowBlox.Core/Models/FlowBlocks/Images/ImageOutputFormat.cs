using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

public enum ImageOutputFormat
{
    [Display(Name = "PNG")]
    Png,

    [Display(Name = "JPEG")]
    Jpeg,

    [Display(Name = "WebP")]
    Webp,

    [Display(Name = "BMP")]
    Bmp
}
