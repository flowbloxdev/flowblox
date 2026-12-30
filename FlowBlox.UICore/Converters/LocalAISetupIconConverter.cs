using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Platform;
using FlowBlox.UICore.Avalonia.Utilities;

namespace FlowBlox.UICore.Avalonia.Converters;

public sealed class LocalAISetupIconConverter : IValueConverter
{
    private static readonly Geometry Pending = Load("progress-clock.svg");
    private static readonly Geometry Completed = Load("check-circle-outline.svg");
    private static readonly Geometry Failed = Load("alert-circle-outline.svg");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        "CheckCircleOutline" => Completed,
        "AlertCircleOutline" => Failed,
        _ => Pending
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static Geometry Load(string fileName)
    {
        using var source = AssetLoader.Open(new Uri($"avares://FlowBlox.UICore.Avalonia/Resources/Icons/{fileName}"));
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        return SvgIconGeometry.Parse(buffer.ToArray());
    }
}
