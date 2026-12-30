using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace FlowBlox.UICore.Avalonia.Converters;

/// <summary>
/// Adapts existing domain-rendered images; new UI action icons use shared SVG DrawingImages.
/// </summary>
public sealed class CoreImageConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is byte[] data && data.Length > 0)
        {
            using var bytes = new MemoryStream(data);
            return new Bitmap(bytes);
        }

        if (value is not SKImage image)
            return null;

        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = encoded.AsStream();
        return new Bitmap(stream);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
