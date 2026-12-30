using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Utilities;
using Newtonsoft.Json.Linq;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeExtensionManagementAsync(Action<bool, string> check, string directory)
    {
        await using var server = new AccountApiServer(string.Empty);
        server.Extensions = new JArray(new JObject
        {
            ["Guid"] = Guid.NewGuid(),
            ["Name"] = "Synthetic extension",
            ["Description"] = "Initial description",
            ["Active"] = true,
            ["Versions"] = new JArray(new JObject
            {
                ["Version"] = "1.2.3",
                ["Changes"] = "Initial changes",
                ["Released"] = false,
                ["Active"] = true
            })
        });
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiExtensionServiceBaseUrl);
        var previousEndpoint = option.PersistentValue;
        option.PersistentValue = server.Endpoint;
        var window = new Native.ManageUserExtensionsWindow("synthetic-token", new FbUserData { UserName = "synthetic" });
        var completion = window.ShowDialog<bool>(_window);
        try
        {
            await WaitNativePropertyAsync(() => window.ViewModel.Extensions.Count == 1);
            var tree = window.FindControl<TreeView>("ExtensionsTree");
            var extension = window.ViewModel.Extensions.Single();
            tree.SelectedItem = extension;
            await Task.Delay(25);
            check(window.FindControl<TextBox>("ExtensionNameInput").IsReadOnly &&
                  !window.FindControl<Button>("ApplyButton").IsEffectivelyEnabled &&
                  window.FindControl<Button>("CreateVersionButton").IsEffectivelyEnabled,
                "Native extension management selects the shared tree model and preserves the immutable assembly name and clean Apply state");
            window.FindControl<TextBox>("ExtensionDescriptionInput").Text = "Changed catalog description";
            await WaitNativePropertyAsync(() => window.FindControl<Button>("ApplyButton").IsEffectivelyEnabled);
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            var message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
            window.Close();
            check(window.IsVisible && window.ViewModel.IsBusy,
                "Native extension Apply awaits its owned message and blocks closing during the active save");
            ClickOptionsButton(message, "AcceptButton");
            await WaitNativePropertyAsync(() => !window.ViewModel.IsBusy);
            check(!extension.IsDirty && window.IsVisible && !completion.IsCompleted &&
                  server.Requests["PUT extension.php"].Value<string>("Description") == "Changed catalog description",
                "Native extension Apply persists metadata, clears dirty state and keeps the administration window open");

            var root = tree.GetVisualDescendants().OfType<TreeViewItem>().First(item => ReferenceEquals(item.DataContext, extension));
            root.IsExpanded = true;
            var version = extension.Versions.Single();
            tree.SelectedItem = version;
            await WaitNativePropertyAsync(() => window.FindControl<Button>("PublishButton").IsEffectivelyEnabled);
            window.FindControl<TextBox>("ChangesInput").Text = "Corrected release notes";
            await WaitNativePropertyAsync(() => version.IsDirty);
            check(!window.FindControl<Button>("PublishButton").IsEffectivelyEnabled,
                "Native extension-version edits immediately disable publication until their pending changes are applied");
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
            ClickOptionsButton(message, "AcceptButton");
            await WaitNativePropertyAsync(() => window.FindControl<Button>("PublishButton").IsEffectivelyEnabled);
            InvokeOptionsButton(window.FindControl<Button>("PublishButton"));
            message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
            ClickOptionsButton(message, "AcceptButton");
            await Task.Delay(50);
            window.UpdateLayout();
            check(version.Released && !window.FindControl<Button>("PublishButton").IsEffectivelyEnabled &&
                  !window.FindControl<Button>("DeleteVersionButton").IsEffectivelyEnabled &&
                  window.GetVisualDescendants().OfType<ActionImage>().Any(icon => icon.ResourceKey == "Extensions.Image.Released") &&
                  server.Requests["PUT version.php"].Value<bool>("Released"),
                "Native publication immediately refreshes the released tree icon and prevents publishing or deleting the version again");
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-manage-extensions.png"));
        }
        finally
        {
            if (window.IsVisible)
                window.Close();
            option.PersistentValue = previousEndpoint;
        }
    }
}
