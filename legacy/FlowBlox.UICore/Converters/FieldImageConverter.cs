using System.Globalization;
using System.Windows.Data;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.IconPacks;
using SkiaSharp;

namespace FlowBlox.UICore.Converters;

public sealed class FieldImageConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is SKImage image)
            return SkiaWpfImageHelper.ConvertToImageSource(image);

        if (value is byte[] data && data.Length > 0)
        {
            using var stream = new System.IO.MemoryStream(data);
            var bitmap = new System.Windows.Media.Imaging.BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        return WpfIconHelper.CreateMaterialIcon(PackIconMaterialKind.CubeOutline, 14);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
