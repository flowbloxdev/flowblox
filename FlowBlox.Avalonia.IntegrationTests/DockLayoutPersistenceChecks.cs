using System;
using System.Linq;
using Dock.Model.Core;
using Dock.Model.Controls;
using Dock.Model.Mvvm.Controls;
using Dock.Serializer;
using FlowBlox.AppWindow.Contents;
using FlowBlox.AvaloniaDesktop.Docking;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private static void CheckDockLayoutTitles(Action<bool, string> check)
    {
        foreach (var panel in new IDockable[] { new PanelTool(), new PanelDocument() })
        {
            panel.Id = nameof(NativePanel);
            panel.Title = "Previous localized caption";
            var root = new WorkspaceRoot
            {
                VisibleDockables = [new ToolDock
                {
                    Id = "TestDock",
                    Proportion = 0.37,
                    VisibleDockables = [panel],
                    ActiveDockable = panel
                }]
            };
            var serializer = new DockSerializer();
            var json = JObject.Parse(serializer.Serialize<IRootDock>(root));
            var storedPanel = json.DescendantsAndSelf().OfType<JObject>()
                .Single(value => value.Value<string>("Id") == panel.Id);
            check(storedPanel.Property("Title") == null, $"{panel.GetType().Name} captions are excluded from persisted layouts");

            storedPanel["Title"] = "Obsolete caption from an older layout";
            var restored = serializer.Deserialize<IRootDock>(json.ToString());
            using var content = new NativePanel { Text = "Current localized caption" };
            var factory = new WorkspaceFactory([content]);
            factory.InitLayout(restored);
            var loaded = factory.GetDockable<IDockable>(panel.Id);
            check(loaded.Title == content.Text && Math.Abs(loaded.Owner.Proportion - 0.37) < 0.00001,
                $"{panel.GetType().Name} restores the current caption while retaining its saved dock position");
        }
    }
}
