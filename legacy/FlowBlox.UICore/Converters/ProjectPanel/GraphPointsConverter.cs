using FlowBlox.UICore.Shared.Models;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace FlowBlox.UICore.Converters.ProjectPanel;

public sealed class GraphPointsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        new PointCollection(((IEnumerable<GraphPoint>)value).Select(point => new Point(point.X, point.Y)));

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
