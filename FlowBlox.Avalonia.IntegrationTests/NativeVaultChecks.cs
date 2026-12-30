using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Vault;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeVaultAsync(Action<bool, string> check, string directory)
    {
        // The native runner redirects all option storage into this run's TestResults directory.
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.VaultValues);
        option.PersistentValue = "[]";
        _window.Menus.SelectMany(menu => menu.DropDownItems).Single(entry => entry.Text == "Vault").Execute(null);
        var window = (Native.VaultWindow)await WaitForOptionsChildAsync(_window);
        try
        {
            check(window.Owner == _window && !window.FindControl<Button>("ApplyButton").IsEffectivelyEnabled &&
                  !window.FindControl<Button>("DeleteButton").IsEffectivelyEnabled,
                "Vault menu opens the native owned dialog with clean and empty selection actions disabled");
            ClickOptionsButton(window, "AddButton");
            var name = window.FindControl<TextBox>("NameEditor");
            var value = window.FindControl<TextBox>("ValueEditor");
            name.Text = "Api token";
            value.Text = "synthetic-vault-secret";
            await WaitNativePropertyAsync(() => window.ViewModel.SelectedEntry.Value == "synthetic-vault-secret");
            window.FindControl<ToggleButton>("MaskValueButton").SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            await WaitNativePropertyAsync(() => value.PasswordChar != '\0');
            check(window.ViewModel.SelectedEntry.IsPassword && !window.ViewModel.SelectedEntry.Preview.Contains("secret"),
                "Vault mask updates protected metadata and hides the secret in both editor and list preview");
            ClickOptionsButton(window, "ApplyButton");
            await WaitNativePropertyAsync(() => !window.ViewModel.IsDirty);
            var saved = FlowBloxVault.Load().Single();
            check(window.IsVisible && saved.Name == "ApiToken" && saved.IsPassword &&
                  FlowBloxVault.Resolve("$Vault::ApiToken") == "synthetic-vault-secret" &&
                  !File.ReadAllText(GlobalPaths.GlobalConfigurationXml).Contains("synthetic-vault-secret"),
                "Vault Apply keeps the window open, normalizes names and persists a protected resolvable value");
            await WaitNativePropertyAsync(() => window.FindControl<ListBox>("EntriesList").ContainerFromIndex(0) is ListBoxItem);
            await Task.Delay(100);
            window.UpdateLayout();
            check(name.IsEffectivelyVisible && name.Bounds.Width > 200 && value.Bounds.Width > 200 &&
                  window.FindControl<ListBox>("EntriesList").ContainerFromIndex(0).Bounds.Height > 0,
                "Vault realizes its selected card and stretches the visible editors across the available column");
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-vault.png"));
            ClickOptionsButton(window, "BackButton");
            await WaitNativePropertyAsync(() => !window.IsVisible);

            _window.Menus.SelectMany(menu => menu.DropDownItems).Single(entry => entry.Text == "Vault").Execute(null);
            window = (Native.VaultWindow)await WaitForOptionsChildAsync(_window);
            window.FindControl<ListBox>("EntriesList").SelectedIndex = 0;
            await WaitNativePropertyAsync(() => window.ViewModel.HasSelection);
            check(window.FindControl<TextBox>("ValueEditor").PasswordChar != '\0' && !window.ViewModel.IsDirty,
                "Selecting a persisted password restores masking without marking the working copy dirty");
            ClickOptionsButton(window, "AddButton");
            window.FindControl<TextBox>("NameEditor").Text = "ApiToken";
            await WaitNativePropertyAsync(() => window.ViewModel.SelectedEntry.Name == "ApiToken");
            ClickOptionsButton(window, "ApplyButton");
            var error = await WaitForOptionsChildAsync(window);
            check(error.Owner == window && window.ViewModel.IsDirty && FlowBloxVault.Load().Count == 1,
                "Duplicate names show the existing owned message and leave persisted entries unchanged");
            ClickOptionsButton(error, "AcceptButton");
            ClickOptionsButton(window, "DeleteButton");
            check(window.ViewModel.Entries.Count == 1 && !window.ViewModel.HasSelection,
                "Deleting a draft clears selection while retaining the applied Vault entry");
            window.Close();
            var confirmation = await WaitForOptionsChildAsync(window);
            ClickOptionsButton(confirmation, "CancelButton");
            await WaitNativePropertyAsync(() => !window.OwnedWindows.Any());
            check(window.IsVisible && window.ViewModel.IsDirty, "Rejecting dirty close keeps the Vault working copy open");
            window.Close();
            confirmation = await WaitForOptionsChildAsync(window);
            ClickOptionsButton(confirmation, "AcceptButton");
            await WaitNativePropertyAsync(() => !window.IsVisible);
            check(FlowBloxVault.Load().Single().Name == "ApiToken",
                "Confirming discard closes the native Vault without overwriting the applied entry");
        }
        finally
        {
            if (window.IsVisible)
            {
                foreach (var child in window.OwnedWindows.ToArray())
                    child.Close();
                window.Close();
                if (window.IsVisible)
                {
                    var confirmation = await WaitForOptionsChildAsync(window);
                    ClickOptionsButton(confirmation, "AcceptButton");
                }
            }
        }
    }
}
