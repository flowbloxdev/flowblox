using System.Globalization;
using Avalonia.Data.Converters;
using FlowBlox.Core.Extensions;

namespace FlowBlox.UICore.Avalonia.Converters;

public sealed class EnumDisplayNameConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Enum enumValue ? enumValue.GetDisplayName() : value?.ToString();

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
