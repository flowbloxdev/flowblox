using System.Globalization;
using Avalonia.Data.Converters;

namespace FlowBlox.UICore.Avalonia.Converters;

public sealed class ExtensionVersionStatusConverter : IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var dirty = values.Count > 0 && values[0] is true;
        var released = values.Count > 1 && values[1] is true;
        return "Extensions.Image." + (dirty ? "Dirty" : released ? "Released" : "Draft");
    }
}
