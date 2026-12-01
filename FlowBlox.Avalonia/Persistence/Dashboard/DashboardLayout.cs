using System.Collections.Generic;

namespace FlowBlox.AvaloniaDesktop.Persistence.Dashboard;

/// <summary>
/// Dashboard sizing and visibility shared across refreshes and application sessions.
/// </summary>
public sealed class DashboardLayout
{
    public const double DefaultHeight = 240;
    public const double DefaultWidth = 320;
    public const double MinimumHeight = 160;
    public const double MaximumHeight = 720;
    public const double MinimumWidth = 260;
    public const double MaximumWidth = 960;

    public double Height { get; set; } = DefaultHeight;
    public Dictionary<string, double> Widths { get; set; } = new();
    public HashSet<string> HiddenSections { get; set; } = new();
}
