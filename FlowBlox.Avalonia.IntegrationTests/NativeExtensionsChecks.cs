using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Controls;
using FlowBlox.UICore.Avalonia.Utilities;
using Newtonsoft.Json.Linq;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeExtensionsAsync(Action<bool, string> check, string directory)
    {
        await using var server = new AccountApiServer(string.Empty);
        server.Extensions = new JArray(new JObject
        {
            ["Guid"] = Guid.NewGuid(),
            ["Name"] = "Synthetic catalog extension",
            ["Description"] = "Synthetic extension description",
            ["CreatedBy"] = 1,
            ["Versions"] = new JArray(new JObject
            {
                ["Version"] = "1.0.0", ["Dependencies"] = new JArray(), ["Released"] = true
            }, new JObject
            {
                ["Version"] = "2.0.0", ["Dependencies"] = new JArray(), ["Released"] = true
            })
        });
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiExtensionServiceBaseUrl);
        var previousEndpoint = option.PersistentValue;
        option.PersistentValue = server.Endpoint;
        var project = new FlowBloxProject { ProjectName = "Synthetic extensions" };
        var window = new Native.ExtensionsWindow(_ => throw new InvalidOperationException("Unexpected restart in metadata-only checks."), project);
        var completion = window.ShowDialog<bool>(_window);
        try
        {
            await WaitNativePropertyAsync(() => window.ViewModel.SearchResults.Count == 1);
            window.FindControl<ListBox>("ExtensionCards").SelectedIndex = 0;
            var picker = window.FindControl<ComboBox>("VersionPicker");
            picker.IsDropDownOpen = true;
            await WaitNativePropertyAsync(() => picker.IsDropDownOpen);
            check(picker.IsDropDownOpen && picker.ItemCount == 2,
                "Native extension catalog opens its offered-version dropdown through the native ComboBox");
            picker.SelectedIndex = 0;
            picker.IsDropDownOpen = false;
            InvokeOptionsButton(window.FindControl<Button>("AddButton"));
            await WaitNativePropertyAsync(() => project.Extensions.Count == 1);
            check(project.Extensions.Single().Version == "1.0.0" &&
                  !window.FindControl<Button>("AddButton").IsEffectivelyEnabled &&
                  window.FindControl<Button>("RemoveButton").IsEffectivelyEnabled &&
                  window.FindControl<Button>("ReloadButton").IsEffectivelyEnabled,
                "Native extension installation retains the original project metadata contract and updates Add, Remove and Reload availability");
            picker.SelectedIndex = 1;
            InvokeOptionsButton(window.FindControl<Button>("UpdateButton"));
            await WaitNativePropertyAsync(() => project.Extensions.Single().Version == "2.0.0");
            InvokeOptionsButton(window.FindControl<Button>("RemoveButton"));
            await WaitNativePropertyAsync(() => project.Extensions.Count == 0);
            check(window.FindControl<Button>("AddButton").IsEffectivelyEnabled &&
                  !window.FindControl<Button>("RemoveButton").IsEffectivelyEnabled,
                "Native extension Update and Remove keep the selected version and project extension collection synchronized without loading a plugin");
            window.UpdateLayout();
            var header = window.GetVisualDescendants().OfType<DialogHeader>().Single();
            window.Width = 960;
            await Task.Delay(50);
            window.UpdateLayout();
            check(header.Bounds.Width > window.ClientSize.Width - 40 &&
                  header.GetVisualDescendants().OfType<ActionImage>().Single().Bounds.Width == 32 &&
                  window.FindControl<ListBox>("ExtensionCards").Bounds.Width > window.ClientSize.Width * 0.55,
                "Resizing a native dialog keeps the shared header and list stretched while preserving the original 32 DIP title icon");
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-extension-catalog.png"));
        }
        finally
        {
            window.Close();
            option.PersistentValue = previousEndpoint;
        }

        var assembly = typeof(FlowBloxProject).Assembly;
        window = new Native.ExtensionsWindow(_ => throw new InvalidOperationException("Unexpected restart in offline checks."), project,
            loadRemoteData: false, selectLibrary: () => Task.FromResult(assembly.Location));
        completion = window.ShowDialog<bool>(_window);
        try
        {
            window.FindControl<TabControl>("ExtensionTabs").SelectedItem = window.FindControl<TabItem>("OfflineTab");
            InvokeOptionsButton(window.FindControl<Button>("AddOfflineButton"));
            var grid = window.FindControl<DataGrid>("OfflineGrid");
            grid.SelectedIndex = 0;
            InvokeOptionsButton(window.FindControl<Button>("SelectFileButton"));
            await WaitNativePropertyAsync(() => window.ViewModel.OfflineExtensions.Single().OfflineExtensionPath == assembly.Location);
            check(project.Extensions.Single().Name == assembly.GetName().Name && !project.Extensions.Single().Online &&
                  window.FindControl<Button>("ReloadButton").IsEffectivelyEnabled,
                "Native offline extension selection reads local library metadata and adds the same entry to the project and installed collection");
            InvokeOptionsButton(window.FindControl<Button>("RemoveOfflineButton"));
            check(project.Extensions.Count == 0 && window.ViewModel.InstalledExtensions.Count == 0,
                "Native offline removal clears the local and installed lists together without deleting the library file");
        }
        finally
        {
            window.Close();
        }
    }
}
