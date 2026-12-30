using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using NativeProperties = FlowBlox.UICore.Avalonia.Views.PropertyView;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task RunNativePropertyChecksAsync(Action<bool, string> check, string directory, bool compatibilityOnly = false, bool dialogsOnly = false, bool deletionOnly = false)
    {
        var protocol = FlowBlox.Core.Util.FlowBloxOptions.GetOptionInstance()
            .GetOption(FlowBlox.Core.Constants.OptionsConstants.PathsDeepCopierProtocolDir);
        var originalProtocolPath = protocol.PersistentValue;
        try
        {
            protocol.PersistentValue = Path.Combine(directory, "copy_protocols");
            if (deletionOnly)
            {
                await CheckNativeTableMappingDeletionAsync(check, directory);
                return;
            }
            if (compatibilityOnly)
            {
                await CheckListViewEditRefreshAsync(null, directory, check);
                await CheckSingleLineEditorSizingAsync(directory, check);
                return;
            }
            if (!dialogsOnly)
            {
            await CheckNativePropertyScalarsAsync(check, directory);
            await CheckNativePropertyDependenciesAsync(check, directory);
            await CheckNativePropertyCollectionsAsync(check, directory);
            await CheckNativePropertySplitAsync(check, directory);
            await CheckNativePropertyChoicesAsync(check, directory);
            await CheckNativePropertyCodeAsync(check, directory);
            await CheckNativePropertyGroupsAsync(check);
            }
            await CheckNativePropertyWindowAsync(check, directory);
            await CheckNativeManagedObjectDialogsAsync(check, directory);
            await CheckNativeToolboxInsertionAsync(check, directory);
            await CheckNativeFieldTypeTabsAsync(check, directory);
            await CheckNativeFieldPickerAsync(check, directory);
            await CheckNativeReferencedFieldNamesAsync(check);
            await CheckNativeTableMappingDeletionAsync(check, directory);
            await CheckNativeContentEditorsAsync(check, directory);
        }
        finally
        {
            protocol.PersistentValue = originalProtocolPath;
        }
    }

    private async Task CheckNativePropertyScalarsAsync(Action<bool, string> check, string directory)
    {
        var target = new NativePropertySettings();
        target.OnAfterLoad();
        using var model = new PropertyViewModel();
        var notifications = 0;
        target.PropertyChanged += (_, _) => notifications++;
        model.Open(target, deepCopy: false);
        var view = new NativeProperties { DataContext = model };
        var dialog = new Window { Width = 720, Height = 820, Content = view, ShowInTaskbar = false };
        try
        {
            dialog.Show(_window);
            await Task.Delay(150);
            dialog.UpdateLayout();
            check(!model.IsDirty && notifications == 0 && model.Tabs.Count == 1,
                "Native schema initialization skips hidden groups without marking the target modified");
            var ratio = FindNativePropertyEditor<TextBox>(view, nameof(target.Ratio));
            ratio.Text = "2,5";
            check(target.Ratio == 2.5 && model.IsDirty && notifications == 1,
                "Native numeric user commit accepts comma decimals and publishes one model notification");
            model.IsDirty = false;
            ratio.Text = "invalid";
            check(target.Ratio == 2.5 && model.HasErrors && !model.IsDirty,
                "Invalid numeric draft stays visible and reports validation without changing the model");
            ratio.Text = "3.25";
            check(target.Ratio == 3.25 && !model.HasErrors,
                "Correcting the numeric draft clears validation and commits the replacement value");
            var count = FindNativePropertyEditor<TextBox>(view, nameof(target.Count));
            count.Text = "101";
            check(target.Count == 101 && model.HasErrors,
                "Range-invalid working-copy input reports annotation errors and remains editable before Save");
            count.Text = "12";
            FindNativePropertyEditor<TextBox>(view, nameof(target.OptionalCount)).Text = string.Empty;
            check(target.Count == 12 && target.OptionalCount == null && !model.HasErrors,
                "Native integer correction and nullable empty input preserve their declared types");
            FindNativePropertyEditor<CheckBox>(view, nameof(target.Enabled)).IsChecked = true;
            var choice = FindNativePropertyEditor<ComboBox>(view, nameof(target.Choice));
            choice.SelectedItem = choice.ItemsSource.Cast<PropertySelectionItem>().Single(item => Equals(item.Value, DayOfWeek.Friday));
            var date = FindNativePropertyEditor<CalendarDatePicker>(view, nameof(target.Date));
            date.SelectedDate = new DateTime(2027, 1, 3);
            check(target.Enabled == true && target.Choice == DayOfWeek.Friday && target.Date == new DateTime(2027, 1, 3),
                "Generated nullable boolean, enum and date controls commit typed values through the same adapter");
            var readOnly = FindNativePropertyEditor<TextBox>(view, nameof(target.ReadOnly));
            check(readOnly.IsReadOnly && target.ReadOnly == "Read only",
                "A getter-only property remains selectable and read-only in the generated form");
            model.IsDirty = false;
            var commits = 0;
            model.Editors.Single(editor => editor.Property.Name == nameof(target.Ratio)).Value.Committed += (_, _) => commits++;
            target.Ratio = 9;
            target.Publish(nameof(target.Ratio));
            await Task.Delay(30);
            check(ratio.Text == "9" && !model.IsDirty && commits == 0,
                "Model-to-view refresh changes the visible native draft without reporting a user commit");
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-property-scalars.png"));
        }
        finally
        {
            dialog.Close();
        }
    }

    private async Task CheckNativePropertyDependenciesAsync(Action<bool, string> check, string directory)
    {
        var target = new NativePropertySettings();
        target.OnAfterLoad();
        using var model = new PropertyViewModel();
        model.Open(target, deepCopy: false);
        var view = new NativeProperties { DataContext = model };
        var dialog = new Window { Width = 720, Height = 820, Content = view, ShowInTaskbar = false };
        try
        {
            dialog.Show(_window);
            await Task.Delay(150);
            var detailState = model.Tabs.SelectMany(tab => tab.Controls).Single(state => state.PropertyName == nameof(target.Details));
            var dependentNotifications = 0;
            target.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(target.Details))
                    dependentNotifications++;
            };
            var toggle = FindNativePropertyEditor<CheckBox>(view, nameof(target.Enabled));
            toggle.IsChecked = true;
            toggle.IsChecked = false;
            toggle.IsChecked = true;
            check(detailState.IsActive && dependentNotifications == 3,
                "Repeated native activation changes refresh the dependent property on every transition");
            target.Locked = true;
            target.Publish(nameof(target.Enabled));
            await WaitNativePropertyAsync(() => view.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Any(host => host.Name == "Editor_" + nameof(target.Details) && host.GetVisualDescendants().OfType<TextBox>().Any()));
            var details = FindNativePropertyEditor<TextBox>(view, nameof(target.Details));
            check(!detailState.IsEnabled && details.IsReadOnly,
                "Dynamic read-only state protects the editor and its containing property row");
            var secret = FindNativePropertyEditor<TextBox>(view, nameof(target.Secret));
            check(secret.PasswordChar != '\0', "Dynamic password presentation updates the existing native editor");
            var beforeReveal = target.Secret;
            var dirtyBeforeReveal = model.IsDirty;
            var mask = (global::Avalonia.Controls.Primitives.ToggleButton)secret.InnerRightContent;
            mask.SetCurrentValue(global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty, false);
            check(secret.RevealPassword && target.Secret == beforeReveal && target.Locked && model.IsDirty == dirtyBeforeReveal,
                "Native password reveal changes only local presentation and keeps the model and transaction unchanged");
            target.Locked = false;
            target.Publish(nameof(target.Enabled));
            check(detailState.IsEnabled && !details.IsReadOnly && secret.PasswordChar == '\0',
                "Unlocking restores native editing and password presentation without recreating the form");
            target.Locked = true;
            target.Publish(nameof(target.Enabled));
            check(!secret.RevealPassword && mask.IsChecked == true && target.Secret == beforeReveal,
                "Returning to masked presentation resets local reveal without changing the configured secret");
            var detachedAdapter = model.Editors.Single(editor => editor.Property.Name == nameof(target.Details)).Value;
            var refreshCount = 0;
            detachedAdapter.ModelRefreshed += (_, _) => refreshCount++;
            model.Dispose();
            target.Publish(nameof(target.Enabled));
            check(refreshCount == 0, "Closing the generated form detaches property and dependency subscriptions");
        }
        finally
        {
            dialog.Close();
        }
    }

    private static T FindNativePropertyEditor<T>(NativeProperties view, string propertyName) where T : Control =>
        view.GetVisualDescendants().OfType<PropertyEditorHost>().Single(host => host.Name == "Editor_" + propertyName)
            .GetVisualDescendants().OfType<T>().First();
}
