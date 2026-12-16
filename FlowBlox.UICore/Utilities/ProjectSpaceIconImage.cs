using FlowBlox.Core.Models.Project;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;

namespace FlowBlox.UICore.Utilities;

/// <summary>
/// Retains the Project Space mark's SVG outlines and viewport until WPF renders at the current display DPI.
/// </summary>
internal static class ProjectSpaceIconImage
{
    private static readonly ImageSource NeutralSource = Create(ProjectStatePresentation.NeutralColor);
    private static readonly ImageSource SavedSource = Create(ProjectStatePresentation.SavedColor);
    private static readonly ImageSource ChangesSource = Create(ProjectStatePresentation.WarningColor);
    private static readonly ImageSource ConflictSource = Create(ProjectStatePresentation.ConflictColor);

    public static ImageSource ForState(ProjectSpaceContentState state, ProjectRemoteComparisonState comparison)
    {
        if (comparison == ProjectRemoteComparisonState.Conflict)
            return ConflictSource;
        if (comparison == ProjectRemoteComparisonState.RemoteChanges)
            return ChangesSource;
        return state switch
        {
            ProjectSpaceContentState.Saved => SavedSource,
            ProjectSpaceContentState.LocalChanges => ChangesSource,
            _ => NeutralSource
        };
    }

    private static ImageSource Create(string color)
    {
        var document = XDocument.Parse(Encoding.UTF8.GetString(FlowBlox.Core.FlowBloxIcons.project_space));
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 32, 32))));
        var foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

        foreach (var path in document.Descendants().Where(element => element.Name.LocalName == "path"))
        {
            var geometry = Geometry.Parse(path.Attribute("d").Value).Clone();
            var translation = path.Attribute("transform")?.Value;
            if (translation != null)
            {
                // The shared mark uses translated glyph outlines; preserve those source coordinates exactly.
                var match = Regex.Match(translation, @"^translate\((-?[0-9.]+)[ ,]+(-?[0-9.]+)\)$");
                if (!match.Success)
                    throw new FormatException("Unsupported Project Space SVG transform.");
                geometry.Transform = new TranslateTransform(
                    double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                    double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
            }
            group.Children.Add(new GeometryDrawing(foreground, null, geometry));
        }

        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
