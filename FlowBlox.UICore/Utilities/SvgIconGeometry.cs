using System.Linq;
using System.Text;
using System.Xml.Linq;
using Avalonia.Media;

namespace FlowBlox.UICore.Avalonia.Utilities;

public static class SvgIconGeometry
{
    public static Geometry Parse(byte[] svg)
    {
        var document = XDocument.Parse(Encoding.UTF8.GetString(svg));
        var path = document.Descendants().Single(element => element.Name.LocalName == "path");
        var pathData = path.Attribute("d")?.Value
            ?? throw new InvalidDataException("SVG path data is missing.");
        return Geometry.Parse(pathData);
    }
}
