using System.Text;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Images;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Test.Runtime;
using SkiaSharp;

namespace FlowBloxTest.FlowBlocks.Images;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public class ImageFlowBlockTests : FlowBloxTestsBase
{
    private FlowBloxProject _project = null!;

    [TestInitialize]
    public void Initialize()
    {
        _project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = _project;
    }

    [TestMethod]
    [DataRow(ImageOutputFormat.Png)]
    [DataRow(ImageOutputFormat.Jpeg)]
    [DataRow(ImageOutputFormat.Webp)]
    [DataRow(ImageOutputFormat.Bmp)]
    public void Convert_ProducesRequestedEncodingAndCanBeReadAgain(ImageOutputFormat format)
    {
        var convert = CreatePipe<ImageConvertFlowBlock>(CreateQuadrants(7, 5));
        convert.OutputFormat = format;
        var bytes = Execute(convert);
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        var expectedFormat = format switch
        {
            ImageOutputFormat.Jpeg => SKEncodedImageFormat.Jpeg,
            ImageOutputFormat.Webp => SKEncodedImageFormat.Webp,
            ImageOutputFormat.Bmp => SKEncodedImageFormat.Bmp,
            _ => SKEncodedImageFormat.Png
        };
        Assert.AreEqual(expectedFormat, codec.EncodedFormat);

        var roundTrip = CreatePipe<ImageConvertFlowBlock>(bytes);
        using var image = SKImage.FromEncodedData(Execute(roundTrip));
        Assert.AreEqual(7, image.Width);
        Assert.AreEqual(5, image.Height);
    }

    [TestMethod]
    public void Convert_BmpPreservesPixelsAndBottomUpRowsWithPadding()
    {
        var source = CreateQuadrants(7, 5);
        var convert = CreatePipe<ImageConvertFlowBlock>(source);
        convert.OutputFormat = ImageOutputFormat.Bmp;
        using var expected = SKBitmap.Decode(source);
        using var actual = SKBitmap.Decode(Execute(convert));
        for (var y = 0; y < expected.Height; y++)
        {
            for (var x = 0; x < expected.Width; x++)
                Assert.AreEqual(expected.GetPixel(x, y), actual.GetPixel(x, y), $"Pixel {x}, {y}");
        }
    }

    [TestMethod]
    [DataRow(ImageOutputFormat.Png, true)]
    [DataRow(ImageOutputFormat.Webp, true)]
    [DataRow(ImageOutputFormat.Jpeg, false)]
    [DataRow(ImageOutputFormat.Bmp, false)]
    public void Convert_HandlesTransparencyAccordingToTargetFormat(ImageOutputFormat format, bool retainsAlpha)
    {
        using var source = SKSurface.Create(new SKImageInfo(16, 16));
        source.Canvas.Clear(SKColors.Transparent);
        using var image = source.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var convert = CreatePipe<ImageConvertFlowBlock>(data.ToArray());
        convert.OutputFormat = format;
        convert.BackgroundColor = "#2266AA";
        using var actual = SKBitmap.Decode(Execute(convert));
        var color = actual.GetPixel(8, 8);
        Assert.AreEqual(retainsAlpha ? 0 : 255, (int)color.Alpha);
        if (!retainsAlpha)
        {
            Assert.IsLessThanOrEqualTo(3, Math.Abs(color.Red - 0x22));
            Assert.IsLessThanOrEqualTo(3, Math.Abs(color.Green - 0x66));
            Assert.IsLessThanOrEqualTo(3, Math.Abs(color.Blue - 0xAA));
        }
    }

    [TestMethod]
    public void Convert_SvgHonorsViewBoxAspectRatioAndColorWhileKeepingTransparency()
    {
        var convert = CreatePipe<ImageConvertFlowBlock>(Encoding.UTF8.GetBytes("""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="10 20 20 10">
              <rect x="10" y="20" width="10" height="10" fill="red"/>
            </svg>
            """));
        convert.SvgWidth = 80;
        convert.SvgHeight = 80;
        convert.SvgColor = "#22AA66";
        using var actual = SKBitmap.Decode(Execute(convert));
        Assert.AreEqual(80, actual.Width);
        Assert.AreEqual(40, actual.Height);
        Assert.AreEqual(SKColor.Parse("#22AA66"), actual.GetPixel(10, 10));
        Assert.AreEqual((byte)0, actual.GetPixel(70, 10).Alpha);
    }

    [TestMethod]
    public void Convert_SvgKeepsOriginalGradientWhenNoColorOverrideIsSet()
    {
        var convert = CreatePipe<ImageConvertFlowBlock>(Encoding.UTF8.GetBytes("""
            <svg xmlns="http://www.w3.org/2000/svg" width="40" height="10">
              <defs><linearGradient id="g"><stop stop-color="red"/><stop offset="1" stop-color="blue"/></linearGradient></defs>
              <rect width="40" height="10" style="fill:url('#g')"/>
            </svg>
            """));
        using var actual = SKBitmap.Decode(Execute(convert));
        Assert.IsGreaterThan(actual.GetPixel(1, 5).Blue, actual.GetPixel(1, 5).Red);
        Assert.IsGreaterThan(actual.GetPixel(38, 5).Red, actual.GetPixel(38, 5).Blue);
    }

    [TestMethod]
    [DataRow(40, 40, true, 100.0, 40, 20)]
    [DataRow(40, 40, false, 100.0, 40, 40)]
    [DataRow(0, 30, true, 100.0, 60, 30)]
    [DataRow(30, 0, false, 100.0, 30, 15)]
    [DataRow(0, 0, true, 50.0, 40, 20)]
    public void Resize_ResolvesBoundingBoxMissingSideAndPercentage(
        int width, int height, bool keepRatio, double percent, int expectedWidth, int expectedHeight)
    {
        var resize = CreatePipe<ImageResizeFlowBlock>(CreateQuadrants(80, 40));
        resize.Width = width;
        resize.Height = height;
        resize.KeepRatio = keepRatio;
        resize.ScalePercent = percent;
        using var image = SKImage.FromEncodedData(Execute(resize));
        Assert.AreEqual(expectedWidth, image.Width);
        Assert.AreEqual(expectedHeight, image.Height);
    }

    [TestMethod]
    [DataRow(ImageCropAnchor.TopLeft, 0, 0)]
    [DataRow(ImageCropAnchor.Top, 2, 0)]
    [DataRow(ImageCropAnchor.TopRight, 4, 0)]
    [DataRow(ImageCropAnchor.Left, 0, 1)]
    [DataRow(ImageCropAnchor.Center, 2, 1)]
    [DataRow(ImageCropAnchor.Right, 4, 1)]
    [DataRow(ImageCropAnchor.BottomLeft, 0, 2)]
    [DataRow(ImageCropAnchor.Bottom, 2, 2)]
    [DataRow(ImageCropAnchor.BottomRight, 4, 2)]
    public void Crop_SelectsExpectedPixels(ImageCropAnchor anchor, int left, int top)
    {
        var source = CreateQuadrants(8, 6);
        var crop = CreatePipe<ImageCropFlowBlock>(source);
        crop.Width = 4;
        crop.Height = 4;
        crop.Anchor = anchor;
        using var expected = SKBitmap.Decode(source);
        using var actual = SKBitmap.Decode(Execute(crop));
        Assert.AreEqual(4, actual.Width);
        Assert.AreEqual(4, actual.Height);
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
                Assert.AreEqual(expected.GetPixel(left + x, top + y), actual.GetPixel(x, y));
        }
    }

    [TestMethod]
    [DataRow(ImageScaling.NearestNeighbor, false)]
    [DataRow(ImageScaling.Bilinear, true)]
    [DataRow(ImageScaling.Bicubic, true)]
    public void Resize_SelectedSamplingPreservesHardEdgesOrProducesSmoothTransitions(ImageScaling scaling, bool blends)
    {
        using var bitmap = new SKBitmap(2, 1);
        bitmap.SetPixel(0, 0, SKColors.Black);
        bitmap.SetPixel(1, 0, SKColors.White);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var resize = CreatePipe<ImageResizeFlowBlock>(data.ToArray());
        resize.Width = 20;
        resize.Scaling = scaling;
        using var actual = SKBitmap.Decode(Execute(resize));
        var transition = actual.GetPixel(9, 5).Red;
        Assert.AreEqual(blends, transition > 0 && transition < 255);
    }

    [TestMethod]
    [DataRow(1, 80, 40, 4, 4)]
    [DataRow(2, 80, 40, 75, 4)]
    [DataRow(3, 80, 40, 75, 35)]
    [DataRow(4, 80, 40, 4, 35)]
    [DataRow(5, 40, 80, 4, 4)]
    [DataRow(6, 40, 80, 4, 35)]
    [DataRow(7, 40, 80, 75, 35)]
    [DataRow(8, 40, 80, 75, 4)]
    public void Convert_NormalizesExifOrientationBeforeFurtherProcessing(
        int orientation, int expectedWidth, int expectedHeight, int sourceX, int sourceY)
    {
        using var source = SKImage.FromEncodedData(CreateQuadrants(80, 40));
        using var jpeg = source.Encode(SKEncodedImageFormat.Jpeg, 100);
        var convert = CreatePipe<ImageConvertFlowBlock>(AddExifOrientation(jpeg.ToArray(), orientation));
        using var actual = SKBitmap.Decode(Execute(convert));
        using var expected = SKBitmap.FromImage(source);
        Assert.AreEqual(expectedWidth, actual.Width);
        Assert.AreEqual(expectedHeight, actual.Height);
        var expectedColor = expected.GetPixel(sourceX, sourceY);
        var actualColor = actual.GetPixel(4, 4);
        Assert.IsLessThanOrEqualTo(4, Math.Abs(expectedColor.Red - actualColor.Red));
        Assert.IsLessThanOrEqualTo(4, Math.Abs(expectedColor.Green - actualColor.Green));
    }

    [TestMethod]
    public void Runtime_ChainsConvertResizeAndCropThroughBinaryResultFields()
    {
        var convert = CreatePipe<ImageConvertFlowBlock>(CreateQuadrants(80, 40));
        var resize = CreateFlowBlock<ImageResizeFlowBlock>(convert);
        resize.InputField = convert.ResultField;
        resize.Width = 40;
        var crop = CreateFlowBlock<ImageCropFlowBlock>(resize);
        crop.InputField = resize.ResultField;
        crop.Width = 10;
        crop.Height = 10;
        crop.OutputFormat = ImageOutputFormat.Bmp;

        CreateRuntimeAndExecute(_project);

        var output = crop.GridElementResult.Results.Single().FieldValueMappings.Single().Value;
        using var actual = SKBitmap.Decode(Convert.FromBase64String(output));
        Assert.AreEqual(10, actual.Width);
        Assert.AreEqual(10, actual.Height);
    }

    [TestMethod]
    public void Resize_UsesSelectedScalarFieldWithoutChangingConfiguredWidth()
    {
        var resize = CreatePipe<ImageResizeFlowBlock>(CreateQuadrants(80, 40));
        var width = CreateUserField("TargetWidth");
        width.FieldType = new TypeElement { FieldType = FieldTypes.Integer };
        width.StringValue = "24";
        resize.Width = 12;
        resize.PropertySelectedFieldMap[nameof(ImageResizeFlowBlock.Width)] = width.FullyQualifiedName;
        using var actual = SKImage.FromEncodedData(Execute(resize));
        Assert.AreEqual(24, actual.Width);
        Assert.AreEqual(12, actual.Height);
        Assert.AreEqual(12, resize.Width);
    }

    [TestMethod]
    public void Crop_OversizedRegionReportsScopedErrorAndCompletesWithEmptyResult()
    {
        var crop = CreatePipe<ImageCropFlowBlock>(CreateQuadrants(8, 6));
        crop.Width = 9;
        crop.Height = 4;
        AssertHandledFailure(crop);
    }

    [TestMethod]
    public void Resize_ExcessivePixelCountReportsScopedErrorWithoutAllocatingTarget()
    {
        var resize = CreatePipe<ImageResizeFlowBlock>(CreateQuadrants(8, 6));
        resize.Width = 16384;
        resize.Height = 16384;
        resize.KeepRatio = false;
        AssertHandledFailure(resize);
    }

    [TestMethod]
    [DataRow("not an image")]
    [DataRow("<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><image href='file:///missing.png'/></svg>")]
    [DataRow("<!DOCTYPE svg SYSTEM 'file:///missing.dtd'><svg xmlns='http://www.w3.org/2000/svg'/>")]
    [DataRow("<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><style>@import 'https://example.invalid/x.css';</style></svg>")]
    [DataRow("<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10' xml:base='file:///missing.svg'><use href='#shape'/></svg>")]
    [DataRow("<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><style>@\\69mport 'https://example.invalid/x.css';</style></svg>")]
    public void Convert_InvalidOrExternallyReferencingInputReportsScopedFailure(string text)
    {
        var convert = CreatePipe<ImageConvertFlowBlock>(Encoding.UTF8.GetBytes(text));
        AssertHandledFailure(convert);
    }

    [TestMethod]
    public void ValidateFields_RejectsTextInputAndNonBinaryOutput()
    {
        var convert = CreatePipe<ImageConvertFlowBlock>(CreateQuadrants(8, 6));
        convert.InputField.FieldType = new TypeElement { FieldType = FieldTypes.Text };
        Assert.IsTrue(convert.ValidateObject().ContainsKey(nameof(convert.InputField)));
        convert.InputField.FieldType = new TypeElement { FieldType = FieldTypes.ByteArray };
        convert.ResultFieldFieldType = FieldTypes.Text;
        Assert.IsTrue(convert.ValidateObject().ContainsKey(nameof(convert.ResultField)));
    }

    private T CreatePipe<T>(byte[] bytes) where T : ImagePipeFlowBlock
    {
        var start = CreateFlowBlock<StartFlowBlock>();
        var block = CreateFlowBlock<T>(start);
        block.InputField = CreateUserField("ImageData" + Guid.NewGuid().ToString("N"));
        block.InputField.FieldType = new TypeElement { FieldType = FieldTypes.ByteArray };
        block.InputField.StringValue = Convert.ToBase64String(bytes);
        return block;
    }

    private byte[] Execute(ImagePipeFlowBlock block)
    {
        var errors = new List<string>();
        block.OnError += (_, message) => errors.Add(message);
        Assert.IsTrue(block.Execute(new FlowBloxUnitTestRuntime(_project), null));
        Assert.IsEmpty(errors, string.Join("; ", errors));
        var mapping = block.GridElementResult.Results.Single().FieldValueMappings.Single();
        Assert.AreEqual(FieldTypes.ByteArray, mapping.Field.FieldType.FieldType);
        return Convert.FromBase64String(mapping.Value);
    }

    private void AssertHandledFailure(ImagePipeFlowBlock block)
    {
        var errors = new List<string>();
        block.OnError += (_, message) => errors.Add(message);
        Assert.IsTrue(block.Execute(new FlowBloxUnitTestRuntime(_project), null));
        Assert.HasCount(1, errors);
        Assert.IsFalse(errors[0].Contains("Unexpected", StringComparison.OrdinalIgnoreCase));
        Assert.IsNotNull(block.GridElementResult);
        Assert.IsFalse(block.GridElementResult.Results.SelectMany(row => row.FieldValueMappings)
            .Any(mapping => !string.IsNullOrEmpty(mapping.Value)));
    }

    private static byte[] CreateQuadrants(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
                bitmap.SetPixel(x, y, new SKColor((byte)(x * 255 / width), (byte)(y * 255 / height), 80));
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static byte[] AddExifOrientation(byte[] jpeg, int orientation)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(jpeg, 0, 2);
        writer.Write(new byte[] { 0xFF, 0xE1, 0, 34 });
        writer.Write(Encoding.ASCII.GetBytes("Exif\0\0II"));
        writer.Write((ushort)42);
        writer.Write(8);
        writer.Write((ushort)1);
        writer.Write((ushort)0x112);
        writer.Write((ushort)3);
        writer.Write(1);
        writer.Write((ushort)orientation);
        writer.Write((ushort)0);
        writer.Write(0);
        writer.Write(jpeg, 2, jpeg.Length - 2);
        return stream.ToArray();
    }
}
