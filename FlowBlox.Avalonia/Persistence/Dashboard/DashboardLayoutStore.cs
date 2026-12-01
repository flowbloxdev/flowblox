using System;
using System.Linq;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using Newtonsoft.Json;

namespace FlowBlox.AvaloniaDesktop.Persistence.Dashboard;

/// <summary>
/// Persists dashboard sizes in the existing global options store.
/// </summary>
public static class DashboardLayoutStore
{
    public const string OptionName = "UI.Dashboard.Layout";

    public static DashboardLayout Load()
    {
        try
        {
            var raw = FlowBloxOptions.GetOptionInstance().GetOption(OptionName)?.PersistentValue;
            var layout = string.IsNullOrWhiteSpace(raw)
                ? new DashboardLayout()
                : JsonConvert.DeserializeObject<DashboardLayout>(raw) ?? new DashboardLayout();
            layout.Height = Normalize(layout.Height, DashboardLayout.DefaultHeight, DashboardLayout.MinimumHeight, DashboardLayout.MaximumHeight);
            layout.Widths = (layout.Widths ?? new())
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Key))
                .ToDictionary(
                    entry => entry.Key,
                    entry => Normalize(entry.Value, DashboardLayout.DefaultWidth, DashboardLayout.MinimumWidth, DashboardLayout.MaximumWidth));
            layout.HiddenSections = (layout.HiddenSections ?? new())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToHashSet(StringComparer.Ordinal);
            return layout;
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to load dashboard layout; using default sizes.", exception);
            return new DashboardLayout();
        }
    }

    public static void Save(DashboardLayout layout)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        var option = options.GetOption(OptionName)
            ?? throw new InvalidOperationException("Dashboard layout option is missing.");
        option.PersistentValue = JsonConvert.SerializeObject(layout);
        options.Save(throwOnError: true);
    }

    private static double Normalize(double value, double fallback, double minimum, double maximum)
    {
        return double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
    }
}
