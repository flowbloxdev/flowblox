using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using FlowBlox.UICore.ViewModels.TestView;

namespace FlowBlox.UICore.Avalonia.Converters;

public sealed class TestStatusImageConverter : IValueConverter
{
    public IImage? None { get; set; }
    public IImage? Running { get; set; }
    public IImage? Failed { get; set; }
    public IImage? Succeeded { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        TestCaseStatus.Running => Running,
        TestCaseStatus.Failed => Failed,
        TestCaseStatus.Succeeded => Succeeded,
        _ => None
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
