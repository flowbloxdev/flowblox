using System.Globalization;
using Avalonia.Data.Converters;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Converters;

public sealed class ProjectCreatorNameConverter : IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 2 || values[0] is not int userId)
            return string.Empty;
        var names = values[1] as IReadOnlyDictionary<int, string>;
        if (names != null && names.TryGetValue(userId, out var name))
            return name;
        return string.Format(culture,
            FlowBloxResourceUtil.GetLocalizedString("Format_CreatedBy", typeof(ProjectSpaceTexts)), userId);
    }
}
