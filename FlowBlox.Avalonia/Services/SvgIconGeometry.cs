using System.Linq;
using System.Text;
using System.Xml.Linq;
using Avalonia.Media;

namespace FlowBlox.AvaloniaDesktop.Services;

internal static class SvgIconGeometry
{
    public static Geometry Parse(byte[] svg)
    {
        var document = XDocument.Parse(Encoding.UTF8.GetString(svg));
        var path = document.Descendants().Single(element => element.Name.LocalName == "path");
        return Geometry.Parse(path.Attribute("d").Value);
    }
}
