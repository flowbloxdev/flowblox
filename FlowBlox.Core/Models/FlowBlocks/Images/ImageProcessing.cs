using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using SkiaSharp;
using Svg.Skia;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

/// <summary>
/// CPU-only image operations. Images owned by the caller are never disposed or cached.
/// Encoded output contains a single frame and does not retain source metadata.
/// </summary>
internal static class ImageProcessing
{
    private const long MaximumPixels = 40_000_000;

    public static SKImage Decode(byte[] bytes, int width = 0, int height = 0, string svgColor = "")
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec != null)
        {
            CheckSize(codec.Info.Width, codec.Info.Height);
            using var bitmap = new SKBitmap(codec.Info.Width, codec.Info.Height);
            var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
            if (result != SKCodecResult.Success)
                throw new InvalidDataException($"Image decoding failed: {result}.");

            using var image = SKImage.FromBitmap(bitmap);
            return Orient(image, codec.EncodedOrigin);
        }

        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 16_000_000
        });
        var document = XDocument.Load(reader);
        if (document.Root?.Name != XName.Get("svg", "http://www.w3.org/2000/svg"))
            throw new InvalidDataException("The input is neither a supported raster image nor an SVG.");

        // Never allow an SVG supplied as image data to read local files or access the network.
        foreach (var element in document.Root.DescendantsAndSelf())
        {
            if (element.Name.LocalName == "style" && element.Value.Contains('\\'))
                throw new InvalidDataException("SVG escaped CSS references are not supported.");

            foreach (var attribute in element.Attributes())
            {
                if (attribute.Name == XNamespace.Xml + "base" || attribute.Value.Contains('\\'))
                    throw new InvalidDataException("SVG base URLs and escaped references are not supported.");

                if (attribute.Name.LocalName == "href" && !attribute.Value.TrimStart().StartsWith('#'))
                    throw new InvalidDataException("SVG external references are not supported.");
            }
        }

        var svgText = document.ToString();
        if (document.DescendantNodes().OfType<XProcessingInstruction>().Any()
            || Regex.IsMatch(svgText, @"@import", RegexOptions.IgnoreCase))
            throw new InvalidDataException("SVG external CSS resources are not supported.");

        foreach (Match match in Regex.Matches(svgText, @"url\s*\(([^)]*)\)", RegexOptions.IgnoreCase))
        {
            var reference = match.Groups[1].Value.Trim().Trim('\'', '"');
            if (!reference.StartsWith('#'))
                throw new InvalidDataException("SVG external CSS resources are not supported.");
        }

        using var svg = new SKSvg();
        using var validatedStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgText));
        var picture = svg.Load(validatedStream)
            ?? throw new InvalidDataException("SVG rendering failed.");
        var bounds = picture.CullRect;
        if (!float.IsFinite(bounds.Width) || !float.IsFinite(bounds.Height) || bounds.Width <= 0 || bounds.Height <= 0)
            throw new InvalidDataException("SVG dimensions must be finite and positive.");

        var size = FitSize(bounds.Width, bounds.Height, width, height, true, 100);
        using var surface = CreateSurface(size.Width, size.Height);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(size.Width / bounds.Width, size.Height / bounds.Height);
        canvas.Translate(-bounds.Left, -bounds.Top);
        using var paint = new SKPaint { IsAntialias = true };
        using var colorFilter = string.IsNullOrWhiteSpace(svgColor)
            ? null
            : SKColorFilter.CreateBlendMode(ParseColor(svgColor), SKBlendMode.SrcIn);
        paint.ColorFilter = colorFilter;
        canvas.DrawPicture(picture, paint);
        return surface.Snapshot();
    }

    public static SKImage Resize(
        SKImage image,
        int width,
        int height,
        bool keepRatio,
        double scalePercent,
        ImageScaling scaling)
    {
        var size = FitSize(image.Width, image.Height, width, height, keepRatio, scalePercent);
        var sampling = scaling switch
        {
            ImageScaling.NearestNeighbor => new SKSamplingOptions(SKFilterMode.Nearest),
            ImageScaling.Bilinear => new SKSamplingOptions(SKFilterMode.Linear),
            ImageScaling.Bicubic => new SKSamplingOptions(SKCubicResampler.Mitchell),
            _ => throw new InvalidDataException("Unsupported image scaling method.")
        };
        using var surface = CreateSurface(size.Width, size.Height);
        surface.Canvas.Clear(SKColors.Transparent);
        using var paint = new SKPaint { IsAntialias = true };
        surface.Canvas.DrawImage(
            image,
            new SKRect(0, 0, size.Width, size.Height),
            sampling,
            paint);
        return surface.Snapshot();
    }

    public static SKImage Crop(SKImage image, int width, int height, ImageCropAnchor anchor)
    {
        CheckSize(width, height);
        if (width > image.Width || height > image.Height)
            throw new InvalidDataException("The crop must fit inside the source image. Resize it first if necessary.");

        var horizontal = anchor switch
        {
            ImageCropAnchor.TopLeft or ImageCropAnchor.Left or ImageCropAnchor.BottomLeft => 0,
            ImageCropAnchor.TopRight or ImageCropAnchor.Right or ImageCropAnchor.BottomRight => 2,
            _ => 1
        };
        var vertical = anchor switch
        {
            ImageCropAnchor.TopLeft or ImageCropAnchor.Top or ImageCropAnchor.TopRight => 0,
            ImageCropAnchor.BottomLeft or ImageCropAnchor.Bottom or ImageCropAnchor.BottomRight => 2,
            _ => 1
        };
        if (!Enum.IsDefined(anchor))
            throw new InvalidDataException("Unsupported crop anchor.");

        var left = (image.Width - width) * horizontal / 2;
        var top = (image.Height - height) * vertical / 2;
        using var surface = CreateSurface(width, height);
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.DrawImage(image, -left, -top, new SKSamplingOptions(SKFilterMode.Nearest));
        return surface.Snapshot();
    }

    public static byte[] Encode(SKImage image, ImageOutputFormat format, int quality, string backgroundColor)
    {
        if (quality < 0 || quality > 100)
            throw new InvalidDataException("Image quality must be between 0 and 100.");

        using var surface = CreateSurface(image.Width, image.Height);
        var background = format is ImageOutputFormat.Jpeg or ImageOutputFormat.Bmp
            ? ParseColor(backgroundColor)
            : SKColors.Transparent;
        surface.Canvas.Clear(background);
        surface.Canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        using var output = surface.Snapshot();
        if (format == ImageOutputFormat.Bmp)
            return EncodeBmp(output);

        var encodedFormat = format switch
        {
            ImageOutputFormat.Png => SKEncodedImageFormat.Png,
            ImageOutputFormat.Jpeg => SKEncodedImageFormat.Jpeg,
            ImageOutputFormat.Webp => SKEncodedImageFormat.Webp,
            _ => throw new InvalidDataException("Unsupported image output format.")
        };
        using var encoded = output.Encode(encodedFormat, quality)
            ?? throw new InvalidDataException($"The {format} encoder is unavailable.");
        return encoded.ToArray();
    }

    private static SKColor ParseColor(string value)
    {
        if (value == null || !Regex.IsMatch(value, @"\A#[0-9a-fA-F]{6}\z"))
            throw new InvalidDataException("Image colors must use #RRGGBB notation.");

        return SKColor.Parse(value);
    }

    private static SKSizeI FitSize(float sourceWidth, float sourceHeight, int width, int height, bool keepRatio, double scalePercent)
    {
        double targetWidth;
        double targetHeight;
        if (width == 0 && height == 0)
        {
            targetWidth = sourceWidth * scalePercent / 100;
            targetHeight = sourceHeight * scalePercent / 100;
        }
        else if (keepRatio || width == 0 || height == 0)
        {
            var scale = Math.Min(width == 0 ? double.PositiveInfinity : width / (double)sourceWidth,
                height == 0 ? double.PositiveInfinity : height / (double)sourceHeight);
            targetWidth = sourceWidth * scale;
            targetHeight = sourceHeight * scale;
        }
        else
        {
            targetWidth = width;
            targetHeight = height;
        }

        if (!double.IsFinite(targetWidth) || !double.IsFinite(targetHeight)
            || targetWidth <= 0 || targetHeight <= 0 || targetWidth > 16384 || targetHeight > 16384)
            throw new InvalidDataException("The resulting image dimensions are outside the supported range.");

        var size = new SKSizeI(Math.Max(1, (int)Math.Round(targetWidth)), Math.Max(1, (int)Math.Round(targetHeight)));
        CheckSize(size.Width, size.Height);
        return size;
    }

    private static void CheckSize(int width, int height)
    {
        if (width <= 0 || height <= 0 || width > 16384 || height > 16384 || (long)width * height > MaximumPixels)
            throw new InvalidDataException("Image dimensions exceed the limit of 16384 pixels per side or 40 megapixels.");
    }

    private static SKSurface CreateSurface(int width, int height)
    {
        CheckSize(width, height);
        return SKSurface.Create(new SKImageInfo(width, height))
            ?? throw new InvalidDataException("An image rendering surface could not be allocated.");
    }

    private static SKImage Orient(SKImage image, SKEncodedOrigin origin)
    {
        var swap = origin >= SKEncodedOrigin.LeftTop;
        using var surface = CreateSurface(swap ? image.Height : image.Width, swap ? image.Width : image.Height);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        // Transform encoded pixels into their displayed EXIF orientation before resize/crop.
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, image.Width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, image.Width, 0, -1, image.Height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, image.Height, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, image.Height, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, image.Height, -1, 0, image.Width, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, image.Width, 0, 0, 1),
            _ => SKMatrix.Identity
        };
        canvas.SetMatrix(matrix);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return surface.Snapshot();
    }

    private static byte[] EncodeBmp(SKImage image)
    {
        // Portable BITMAPINFOHEADER with padded, bottom-up 24-bit BGR rows.
        using var bitmap = SKBitmap.FromImage(image);
        var stride = (image.Width * 3 + 3) & ~3;
        var pixelBytes = checked(stride * image.Height);
        using var stream = new MemoryStream(54 + pixelBytes);
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0x4D42);
        writer.Write(54 + pixelBytes);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(image.Width);
        writer.Write(image.Height);
        writer.Write((ushort)1);
        writer.Write((ushort)24);
        writer.Write(0);
        writer.Write(pixelBytes);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        var padding = new byte[stride - image.Width * 3];
        for (var y = image.Height - 1; y >= 0; y--)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var color = bitmap.GetPixel(x, y);
                writer.Write(color.Blue);
                writer.Write(color.Green);
                writer.Write(color.Red);
            }
            writer.Write(padding);
        }
        return stream.ToArray();
    }
}
