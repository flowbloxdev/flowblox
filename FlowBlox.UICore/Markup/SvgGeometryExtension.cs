using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using FlowBlox.UICore.Avalonia.Utilities;

namespace FlowBlox.UICore.Avalonia.Markup;

public sealed class SvgGeometryExtension : MarkupExtension
{
    private readonly byte[]? _svg;
    private readonly string? _source;

    public SvgGeometryExtension(byte[] svg)
    {
        _svg = svg;
    }

    public SvgGeometryExtension(string source)
    {
        _source = source;
    }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (_svg != null)
            return SvgIconGeometry.Parse(_svg);

        using var source = AssetLoader.Open(new Uri(_source!, UriKind.Absolute));
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        return SvgIconGeometry.Parse(buffer.ToArray());
    }
}
