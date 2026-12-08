using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Resources;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FlowBlox.UICore.PopUp.Utilities;

internal static class PopUpImageResourceHelper
{
    public static byte[] GetImageData(ResourceManager resourceManager, string resourceName)
    {
        if (resourceManager.GetObject(resourceName) is not Bitmap bitmap)
            return null;

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    public static ImageSource CreateImageSource(byte[] image)
    {
        if (image == null || image.Length == 0)
            return null;

        using var stream = new MemoryStream(image, writable: false);
        var source = new BitmapImage();
        source.BeginInit();
        source.CacheOption = BitmapCacheOption.OnLoad;
        source.StreamSource = stream;
        source.EndInit();
        source.Freeze();
        return source;
    }
}
