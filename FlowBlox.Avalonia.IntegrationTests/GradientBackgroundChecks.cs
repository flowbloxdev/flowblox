using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FlowBlox.AvaloniaDesktop.Controls;
using SkiaSharp;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private void CheckGradientBackground(Action<bool, string> check, string directory)
    {
        var brushes = new GradientBrush[3];
        var keys = new[] { "DashboardBackground", "DashboardPetrolLight", "DashboardVioletLight" };
        for (var index = 0; index < keys.Length; index++)
        {
            if (!_window.TryFindResource(keys[index], out var resource))
                throw new InvalidOperationException("Missing gradient resource: " + keys[index]);
            brushes[index] = (GradientBrush)resource;
        }

        foreach (var scale in new[] { 1.0, 1.5 })
        {
            var suffix = (int)(scale * 100);
            using var original = RenderGradientBackground(brushes, false, scale);
            using var dithered = RenderGradientBackground(brushes, true, scale);
            using var repeated = RenderGradientBackground(brushes, true, scale);
            using (var output = File.Create(Path.Combine(directory, $"gradient-before-{suffix}.png")))
                original.Encode(output, SKEncodedImageFormat.Png, 100);
            using (var output = File.Create(Path.Combine(directory, $"gradient-after-{suffix}.png")))
                dithered.Encode(output, SKEncodedImageFormat.Png, 100);

            var maximumColorChange = 0;
            var redChange = 0.0;
            var greenChange = 0.0;
            var blueChange = 0.0;
            var sampleCount = 0;
            var stable = true;
            for (var y = 0; y < original.Height; y += 7)
            {
                for (var x = 0; x < original.Width; x += 7)
                {
                    var before = original.GetPixel(x, y);
                    var after = dithered.GetPixel(x, y);
                    redChange += after.Red - before.Red;
                    greenChange += after.Green - before.Green;
                    blueChange += after.Blue - before.Blue;
                    sampleCount++;
                    maximumColorChange = Math.Max(maximumColorChange,
                        Math.Max(Math.Abs(before.Red - after.Red),
                            Math.Max(Math.Abs(before.Green - after.Green), Math.Abs(before.Blue - after.Blue))));
                    stable &= after == repeated.GetPixel(x, y);
                }
            }

            var originalRun = LongestConstantGradientRun(original);
            var ditheredRun = LongestConstantGradientRun(dithered);
            // Three independently rounded source layers can differ by up to three channel levels
            // from a single composed-and-dithered pass. Check mean color too, to reject a palette shift.
            check(maximumColorChange <= 3
                    && Math.Abs(redChange / sampleCount) < 1
                    && Math.Abs(greenChange / sampleCount) < 1
                    && Math.Abs(blueChange / sampleCount) < 1,
                $"Dithered gradient preserves the composite palette at {suffix}% (maximum channel change {maximumColorChange})");
            check(ditheredRun < originalRun / 2,
                $"Dithering breaks broad color bands at {suffix}% (longest flat run {originalRun} -> {ditheredRun} pixels)");
            check(stable, $"Gradient dithering remains stable across repeated frames at {suffix}%");
        }
    }

    private static SKBitmap RenderGradientBackground(GradientBrush[] brushes, bool dithered, double scale)
    {
        var panel = new global::Avalonia.Controls.Grid();
        if (dithered)
        {
            panel.Children.Add(new DitheredGradient
            {
                Brush = brushes[0],
                FirstAccent = brushes[1],
                SecondAccent = brushes[2]
            });
        }
        else
        {
            foreach (var brush in brushes)
                panel.Children.Add(new Border { Background = brush });
        }

        var size = new Size(1420, 900);
        panel.Measure(size);
        panel.Arrange(new Rect(size));
        using var rendered = new RenderTargetBitmap(
            new PixelSize((int)(size.Width * scale), (int)(size.Height * scale)),
            new Vector(96 * scale, 96 * scale));
        rendered.Render(panel);
        using var stream = new MemoryStream();
        rendered.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private static int LongestConstantGradientRun(SKBitmap bitmap)
    {
        var y = (int)(bitmap.Height * 0.88);
        var longest = 1;
        var current = 1;
        for (var x = 1; x < bitmap.Width; x++)
        {
            current = bitmap.GetPixel(x, y) == bitmap.GetPixel(x - 1, y) ? current + 1 : 1;
            longest = Math.Max(longest, current);
        }
        return longest;
    }
}
