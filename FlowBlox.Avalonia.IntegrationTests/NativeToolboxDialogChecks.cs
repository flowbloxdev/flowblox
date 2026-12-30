using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Selection;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Models.Toolbox;
using NativeWindow = FlowBlox.UICore.Avalonia.Views.PropertyWindow;
using NativeToolbox = FlowBlox.UICore.Avalonia.Views.ToolboxWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeToolboxInsertionAsync(Action<bool, string> check, string directory)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        var names = new[] { OptionsConstants.PathsToolboxUserFile, OptionsConstants.PathsToolboxDir, OptionsConstants.PathsToolboxCacheDir };
        var originalValues = names.Select(name => options.GetOption(name).PersistentValue).ToArray();
        var toolboxDirectory = Path.Combine(directory, "toolbox");
        var cache = Path.Combine(toolboxDirectory, "cache");
        Directory.CreateDirectory(cache);
        var userFile = Path.Combine(toolboxDirectory, "user.json");
        File.WriteAllText(userFile, JsonSerializer.Serialize(new ToolboxElementSummary
        {
            ToolboxElements = new()
            {
                new ToolboxElement { Name = "Synthetic regex", ToolboxCategory = FlowBloxToolboxCategory.Regex.Name, Content = "(?<value>\\d+)" }
            }
        }));
        NativeWindow? parent = null;
        try
        {
            options.GetOption(names[0]).PersistentValue = userFile;
            options.GetOption(names[1]).PersistentValue = toolboxDirectory;
            options.GetOption(names[2]).PersistentValue = cache;
            var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
            var regex = registry.CreateFlowBlockUnregistered<RegexSelectorFlowBlock>();
            registry.Register(regex);
            parent = new NativeWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(regex));
            parent.Show(_window);
            await WaitNativePropertyAsync(() => parent.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Any(host => host.Editor.Property.Name == nameof(regex.RegularExpression)));
            var host = parent.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Single(editor => editor.Editor.Property.Name == nameof(regex.RegularExpression));
            InvokeOptionsButton(host.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Toolbox"));
            var toolbox = await WaitNativeOwnedAsync<NativeToolbox>(parent);
            try
            {
                check(ReferenceEquals(toolbox.Owner, parent) && IsNativeCentered(toolbox, parent),
                    "Regex Toolbox opens natively centered over the property window that requested insertion");
                var grid = toolbox.FindControl<DataGrid>("Elements");
                grid.SelectedItem = toolbox.ViewModel.ToolboxElements.Single();
                toolbox.UpdateLayout();
                check(toolbox.FindControl<Button>("SelectButton").IsEffectivelyEnabled,
                    "Selecting the offered regex snippet enables native Toolbox insertion");
                SaveNativeOptionsImage(toolbox, Path.Combine(directory, "native-regex-toolbox.png"));
                InvokeOptionsButton(toolbox.FindControl<Button>("SelectButton"));
                await WaitNativePropertyAsync(() => !toolbox.IsVisible);
            }
            finally
            {
                if (toolbox.IsVisible)
                    toolbox.Close(false);
            }
            await WaitNativePropertyAsync(() => ((RegexSelectorFlowBlock)parent.ViewModel.WorkingCopy).RegularExpression == "(?<value>\\d+)");
            check(parent.ViewModel.IsDirty && string.IsNullOrEmpty(regex.RegularExpression),
                "Toolbox insertion updates the native regex code editor and parent working copy without committing the original");
        }
        finally
        {
            parent?.Close(false);
            for (var index = 0; index < names.Length; index++)
                options.GetOption(names[index]).PersistentValue = originalValues[index];
        }
    }
}
