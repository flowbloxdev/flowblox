using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Models.Dashboard;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Enums;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Interfaces;
using NativeAboutWindow = FlowBlox.UICore.Avalonia.Views.AboutWindow;
using NativeIndexWindow = FlowBlox.UICore.Avalonia.Views.ExecutionIndexWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeProjectFormAsync(Action<bool, string> check, string directory)
    {
        var project = new FlowBlox.Core.Models.Project.FlowBloxProject { ProjectName = "SyntheticForm", ProjectDescription = "Original" };
        var cancelled = new FlowBlox.UICore.Avalonia.Views.CreateEditProjectWindow(project, isEditing: true);
        var cancellation = cancelled.ShowDialog<bool>(_window);
        try
        {
            cancelled.FindControl<TextBox>("DescriptionInput").Text = "Discarded";
            InvokeOptionsButton(cancelled.FindControl<Button>("BackButton"));
            check(!await cancellation && project.ProjectDescription == "Original",
                "Native project form Back discards its draft without changing project metadata");
        }
        finally
        {
            if (cancelled.IsVisible)
                cancelled.Close(false);
        }
        var dialog = new FlowBlox.UICore.Avalonia.Views.CreateEditProjectWindow(project, isEditing: true);
        var completion = dialog.ShowDialog<bool>(_window);
        try
        {
            dialog.FindControl<TextBox>("ProjectNameInput").Text = " ";
            InvokeOptionsButton(dialog.FindControl<Button>("ApplyButton"));
            check(dialog.IsVisible && !string.IsNullOrWhiteSpace(dialog.ViewModel.ErrorText) && project.ProjectName == "SyntheticForm",
                "Native project form rejects a blank name and retains its draft without mutating the project");
            dialog.FindControl<TextBox>("ProjectNameInput").Text = "SyntheticRenamed";
            dialog.FindControl<TextBox>("DescriptionInput").Text = "Updated metadata";
            dialog.FindControl<TextBox>("NoticeInput").Text = "# Synthetic notice";
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-project-form.png"));
            InvokeOptionsButton(dialog.FindControl<Button>("ApplyButton"));
            check(await completion && project.ProjectName == "SyntheticRenamed" && project.ProjectDescription == "Updated metadata"
                  && project.Notice == "# Synthetic notice",
                "Native project form commits its corrected metadata and Markdown notice before closing");
        }
        finally
        {
            if (dialog.IsVisible)
                dialog.Close(false);
        }
    }

    private async Task CheckNativeAboutAsync(Action<bool, string> check, string directory)
    {
        var title = FlowBloxResourceUtil.GetLocalizedString("AppWindow_itmAbout_Text",
            typeof(AvaloniaDesktop.Resources.FlowBloxMainUITexts));
        _window.Menus.SelectMany(menu => menu.DropDownItems).Single(entry => entry.Text == title).Execute(null);
        var dialog = (NativeAboutWindow)await WaitForOptionsChildAsync(_window);
        try
        {
            check(dialog.Owner == _window && dialog.IsVisible && !dialog.CanResize,
                "About menu opens the native read-only dialog owned by the desktop");
            check(dialog.TryFindResource("AboutWindow.Logo", out var logo) && logo is ImageBrush image
                && image.Source != null,
                "About resolves its window-specific logo resource without a WPF resource dependency");
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-about.png"));
            ClickOptionsButton(dialog, "BackButton");
            await Task.Delay(50);
            check(!dialog.IsVisible && _window.IsEnabled, "About Back closes the dialog and restores its desktop owner");
        }
        finally
        {
            dialog.Close();
        }
    }

    private async Task CheckNativeExecutionIndexAsync(Action<bool, string> check, string directory)
    {
        var service = FlowBloxServiceLocator.Instance.GetService<IExecutionIndexDialogService>();
        var edit = service.ShowAsync(7);
        var dialog = (NativeIndexWindow)await WaitForOptionsChildAsync(_window);
        var input = dialog.FindControl<TextBox>("ExecutionIndexTextBox");
        input.Text = "-1";
        await Task.Delay(50);
        check(!dialog.FindControl<Button>("SaveButton").IsEffectivelyEnabled,
            "Execution index rejects negative pasted values before Save");
        input.Text = "0";
        await Task.Delay(50);
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-execution-index.png"));
        ClickOptionsButton(dialog, "SaveButton");
        check(await edit.WaitAsync(TimeSpan.FromSeconds(5)) == 0 && !dialog.IsVisible,
            "Native execution-index Save accepts zero, returns the configured index and closes");

        var remove = service.ShowAsync(7);
        dialog = (NativeIndexWindow)await WaitForOptionsChildAsync(_window);
        ClickOptionsButton(dialog, "RemoveButton");
        check(await remove.WaitAsync(TimeSpan.FromSeconds(5)) == -1,
            "Removing an execution index returns the existing unset sentinel");
        var cancel = service.ShowAsync(7);
        dialog = (NativeIndexWindow)await WaitForOptionsChildAsync(_window);
        dialog.FindControl<TextBox>("ExecutionIndexTextBox").Text = "99";
        ClickOptionsButton(dialog, "BackButton");
        check(await cancel.WaitAsync(TimeSpan.FromSeconds(5)) == null,
            "Execution index Back discards the edited value without an applicable result");
    }

    private async Task CheckNativeDashboardVisibilityAsync(Action<bool, string> check, string directory)
    {
        var firstSection = _window.ShortcutSections.First();
        var testedName = firstSection.TechnicalName;
        var originalVisibility = firstSection.IsVisible;
        ClickOptionsButton(_window, "ManageDashboard");
        var dialog = (FlowBlox.UICore.Avalonia.Views.ManageDashboardWindow)await WaitForOptionsChildAsync(_window);
        var toggle = dialog.GetVisualDescendants().OfType<ToggleSwitch>()
            .Single(control => ((DashboardSectionVisibility)control.DataContext).Name == testedName);
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, !originalVisibility);
        await Task.Delay(50);
        ClickOptionsButton(dialog, "BackButton");
        await Task.Delay(50);
        check(firstSection.IsVisible == originalVisibility,
            "Dashboard Back discards the visibility draft and leaves the workspace unchanged");

        ClickOptionsButton(_window, "ManageDashboard");
        dialog = (FlowBlox.UICore.Avalonia.Views.ManageDashboardWindow)await WaitForOptionsChildAsync(_window);
        toggle = dialog.GetVisualDescendants().OfType<ToggleSwitch>()
            .Single(control => ((DashboardSectionVisibility)control.DataContext).Name == testedName);
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, !originalVisibility);
        await Task.Delay(50);
        var draft = (System.Collections.Generic.IReadOnlyList<DashboardSectionVisibility>)dialog.DataContext;
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-manage-dashboard.png"));
        ClickOptionsButton(dialog, "SaveButton");
        await Task.Delay(100);
        check(draft.Single(section => section.Name == testedName).IsVisible == !originalVisibility
            && firstSection.IsVisible == !originalVisibility && !dialog.IsVisible,
            "Dashboard Save applies its visibility draft through the real host and closes");
        ClickOptionsButton(_window, "ManageDashboard");
        dialog = (FlowBlox.UICore.Avalonia.Views.ManageDashboardWindow)await WaitForOptionsChildAsync(_window);
        toggle = dialog.GetVisualDescendants().OfType<ToggleSwitch>()
            .Single(control => ((DashboardSectionVisibility)control.DataContext).Name == testedName);
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, originalVisibility);
        ClickOptionsButton(dialog, "SaveButton");
        await Task.Delay(50);
    }

    private async Task CheckNativeGridSettingsAsync(Action<bool, string> check, string directory)
    {
        var project = new FlowBloxProject { GridSizeX = 3000, GridSizeY = 1500 };
        var service = FlowBloxServiceLocator.Instance.GetService<IProjectGridSettingsDialogService>();
        var save = service.ShowAsync(project);
        var dialog = (FlowBlox.UICore.Avalonia.Views.ProjectPanelGridSettingsWindow)await WaitForOptionsChildAsync(_window);
        var width = dialog.FindControl<TextBox>("GridWidthTextBox");
        width.Text = "1999";
        await Task.Delay(50);
        ClickOptionsButton(dialog, "SaveButton");
        var message = await WaitForOptionsChildAsync(dialog);
        ClickOptionsButton(message, "AcceptButton");
        check(project.GridSizeX == 3000 && dialog.IsVisible,
            "Grid settings reject a sub-minimum width without changing the project or closing");
        width.Text = "4000";
        dialog.FindControl<TextBox>("GridHeightTextBox").Text = "2000";
        dialog.FindControl<ToggleSwitch>("AutoIncreaseToggle").SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        await Task.Delay(50);
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-grid-settings.png"));
        ClickOptionsButton(dialog, "SaveButton");
        check(await save.WaitAsync(TimeSpan.FromSeconds(5)) && project.GridSizeX == 4000
            && project.GridSizeY == 2000 && project.AutoIncreaseGridSize && !dialog.IsVisible,
            "Grid settings Save reuses validation/persistence and commits all draft values before closing");

        var cancel = service.ShowAsync(project);
        dialog = (FlowBlox.UICore.Avalonia.Views.ProjectPanelGridSettingsWindow)await WaitForOptionsChildAsync(_window);
        dialog.FindControl<TextBox>("GridWidthTextBox").Text = "9999";
        ClickOptionsButton(dialog, "BackButton");
        check(!await cancel.WaitAsync(TimeSpan.FromSeconds(5)) && project.GridSizeX == 4000,
            "Grid settings Back closes without applying its edited dimensions");
    }

    private async Task CheckNativeGenericSelectionAsync(Action<bool, string> check, string directory)
    {
        var choices = new FlowBlox.UICore.Utilities.GenericSelectionHandler<int>(new[] { 10, 20 }, value => $"Choice {value}");
        var service = FlowBloxServiceLocator.Instance.GetService<IGenericSelectionDialogService>();
        var choose = service.ShowAsync("Synthetic selection", "Choose a local fixture value.", choices);
        var dialog = (FlowBlox.UICore.Avalonia.Views.MultiValueSelectionDialog)await WaitForOptionsChildAsync(_window);
        var selector = dialog.FindControl<ComboBox>("ValueSelector");
        selector.SetCurrentValue(SelectingItemsControl.SelectedIndexProperty, 1);
        await Task.Delay(50);
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-generic-selection.png"));
        ClickOptionsButton(dialog, "ConfirmButton");
        check(ReferenceEquals(await choose.WaitAsync(TimeSpan.FromSeconds(5)), choices.Items[1]),
            "Native generic selection returns the original typed DisplayItem chosen through the standard ComboBox");

        var emptyChoices = new FlowBlox.UICore.Utilities.GenericSelectionHandler<int>(Array.Empty<int>(), value => value.ToString());
        var empty = service.ShowAsync("Synthetic empty selection", "No fixture values are available.", emptyChoices);
        dialog = (FlowBlox.UICore.Avalonia.Views.MultiValueSelectionDialog)await WaitForOptionsChildAsync(_window);
        check(!dialog.FindControl<Button>("ConfirmButton").IsEffectivelyEnabled,
            "An empty generic selection disables confirmation instead of accepting a missing item");
        ClickOptionsButton(dialog, "BackButton");
        check(await empty.WaitAsync(TimeSpan.FromSeconds(5)) == null,
            "Generic selection cancellation returns no result");
    }

    private async Task CheckNativeDemoPromptsAsync(Action<bool, string> check, string directory)
    {
        var fixture = new FlowBlox.UICore.ViewModels.DemoPromptItem(
            "Synthetic example",
            "Create a local fixture flow.",
            new DateTime(2026, 1, 1));
        var dialog = new FlowBlox.UICore.Avalonia.Views.DemoPromptsWindow(new[] { fixture });
        var use = dialog.ShowDialog<bool>(_window);
        await Task.Delay(100);
        var button = dialog.FindControl<Button>("UseButton");
        check(!button.IsEffectivelyEnabled, "Example prompts require an explicit selection before Use becomes available");
        dialog.FindControl<ListBox>("PromptsList").SetCurrentValue(SelectingItemsControl.SelectedIndexProperty, 0);
        await Task.Delay(50);
        check(button.IsEffectivelyEnabled, "Selecting an example updates the shared command's enabled state");
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-demo-prompts.png"));
        InvokeOptionsButton(button);
        check(await use.WaitAsync(TimeSpan.FromSeconds(5)) && dialog.SelectedPrompt == fixture.Content,
            "Using an example returns its exact prompt text and closes the native dialog");

        dialog = new FlowBlox.UICore.Avalonia.Views.DemoPromptsWindow(new[] { fixture });
        var cancel = dialog.ShowDialog<bool>(_window);
        await Task.Delay(100);
        dialog.FindControl<ListBox>("PromptsList").SetCurrentValue(SelectingItemsControl.SelectedIndexProperty, 0);
        InvokeOptionsButton(dialog.FindControl<Button>("BackButton"));
        check(!await cancel.WaitAsync(TimeSpan.FromSeconds(5)) && dialog.SelectedPrompt == null,
            "Example prompt Back discards the selection without returning insertion text");
    }

    private async Task CheckNativeUnusedFieldsAsync(Action<bool, string> check, string directory)
    {
        var first = new FieldElement(FieldTypes.Text) { Name = "Alpha" };
        var second = new FieldElement(FieldTypes.Text) { Name = "Beta" };
        var service = FlowBloxServiceLocator.Instance.GetService<IUnusedRequiredFieldsDialogService>();
        var choose = service.ShowAsync(new[] { first, second });
        var dialog = (FlowBlox.UICore.Avalonia.Views.UnusedRequiredFieldsWindow)await WaitForOptionsChildAsync(_window);
        var grid = dialog.FindControl<DataGrid>("FieldsGrid");
        var viewModel = dialog.ViewModel;
        grid.SelectedItem = viewModel.Rows[0];
        grid.CurrentColumn = grid.Columns[0];
        grid.BeginEdit();
        await Task.Delay(50);
        var row = grid.GetVisualDescendants().OfType<DataGridRow>()
            .First(control => ReferenceEquals(control.DataContext, viewModel.Rows[0]));
        var checkbox = row.GetVisualDescendants().OfType<CheckBox>().First();
        checkbox.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        grid.CommitEdit(DataGridEditingUnit.Cell, true);
        await Task.Delay(50);
        check(viewModel.Rows[0].IsSelected && viewModel.AllSelected == null,
            "Editing the native grid checkbox writes back selection and represents the partial header state");
        ClickOptionsButton(dialog, "SelectAllButton");
        await Task.Delay(50);
        check(!dialog.FindControl<Button>("SelectAllButton").IsEffectivelyEnabled
            && dialog.FindControl<Button>("DeselectAllButton").IsEffectivelyEnabled && viewModel.AllSelected == true,
            "Bulk field selection updates grid state and toolbar availability");
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-unused-fields.png"));
        ClickOptionsButton(dialog, "ContinueButton");
        var selected = await choose.WaitAsync(TimeSpan.FromSeconds(5));
        check(selected.Count == 2 && ReferenceEquals(selected[0], first) && ReferenceEquals(selected[1], second),
            "Continue returns the selected original field references for the existing commit pipeline");

        var cancel = service.ShowAsync(new[] { first, second });
        dialog = (FlowBlox.UICore.Avalonia.Views.UnusedRequiredFieldsWindow)await WaitForOptionsChildAsync(_window);
        ClickOptionsButton(dialog, "SelectAllButton");
        ClickOptionsButton(dialog, "BackButton");
        check(await cancel.WaitAsync(TimeSpan.FromSeconds(5)) == null,
            "Unused-field Back aborts the selection without a removal result");
    }

    private async Task CheckNativeNotificationSettingsAsync(Action<bool, string> check, string directory)
    {
        var block = new FlowBlox.Core.Models.FlowBlocks.ControlFlow.DelayFlowBlock();
        var service = FlowBloxServiceLocator.Instance.GetService<INotificationSettingsDialogService>();
        var edit = service.ShowNotificationSettingsAsync(block);
        var dialog = (FlowBlox.UICore.Avalonia.Views.ManageNotificationsWindow)await WaitForOptionsChildAsync(_window);
        var viewModel = (FlowBlox.UICore.ViewModels.ManageNotificationOverridesViewModel)dialog.DataContext;
        var item = viewModel.Items.First();
        var originalType = block.GetCurrentNotificationType(item.EnumValue);
        var chosenType = originalType == FlowBlox.Core.Attributes.NotificationType.Warning
            ? FlowBlox.Core.Attributes.NotificationType.Error : FlowBlox.Core.Attributes.NotificationType.Warning;
        var grid = dialog.FindControl<DataGrid>("NotificationsGrid");
        grid.SelectedItem = item;
        grid.CurrentColumn = grid.Columns[1];
        grid.BeginEdit();
        await Task.Delay(50);
        var editor = grid.GetVisualDescendants().OfType<ComboBox>().Single(control => control.Name == "NotificationTypeEditor");
        editor.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, chosenType);
        await Task.Delay(50);
        check(editor.Items.Count == viewModel.NotificationTypes.Count && block.GetCurrentNotificationType(item.EnumValue) == originalType,
            "Notification dropdown choices bind inside the grid while edits remain a draft");
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-notifications.png"));
        ClickOptionsButton(dialog, "SaveButton");
        await edit.WaitAsync(TimeSpan.FromSeconds(5));
        check(block.GetCurrentNotificationType(item.EnumValue) == chosenType && !dialog.IsVisible,
            "Notification Save commits the active dropdown cell before applying overrides and closing");

        var reset = service.ShowNotificationSettingsAsync(block);
        dialog = (FlowBlox.UICore.Avalonia.Views.ManageNotificationsWindow)await WaitForOptionsChildAsync(_window);
        InvokeOptionsButton(dialog.FindControl<Button>("ResetButton"));
        var confirmation = await WaitForOptionsChildAsync(dialog);
        ClickOptionsButton(confirmation, "AcceptButton");
        await Task.Delay(100);
        check(block.GetCurrentNotificationType(item.EnumValue) == originalType && dialog.IsVisible,
            "Confirmed notification Reset immediately restores defaults and keeps the editor open like the original view");
        InvokeOptionsButton(dialog.FindControl<Button>("BackButton"));
        await reset.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private async Task CheckNativeTransactionMonitorAsync(Action<bool, string> check, string directory)
    {
        using var root = FlowBlox.Core.Provider.FlowBloxRegistryProvider.BeginScopedRegistry(new FlowBloxProject().FlowBloxRegistry);
        FlowBlox.UICore.Factory.TransactionMonitorWindowFactory.Show();
        var dialog = (FlowBlox.UICore.Avalonia.Views.TransactionMonitorWindow)await WaitForOptionsChildAsync(_window);
        var viewModel = dialog.ViewModel;
        FlowBlox.UICore.Factory.TransactionMonitorWindowFactory.Show();
        check(_window.OwnedWindows.OfType<FlowBlox.UICore.Avalonia.Views.TransactionMonitorWindow>().Count() == 1,
            "The existing WPF monitor factory selects and reactivates a single native modeless window");
        var baseline = viewModel.ActiveTransactionCount;
        var transaction = await Task.Run(() => FlowBlox.Core.Provider.FlowBloxRegistryProvider.OpenTransaction(target: new object()));
        var cancelled = false;
        try
        {
            await Task.Delay(100);
            check(viewModel.ActiveTransactionCount == baseline + 1 && viewModel.Transactions.Any(entry => entry.IsCurrent),
                "Background registry changes reach the native monitor through its UI-dispatch adapter");
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-transaction-monitor.png"));
            await Task.Run(() => FlowBlox.Core.Provider.FlowBloxRegistryProvider.CancelTransaction(transaction));
            cancelled = true;
            await Task.Delay(100);
            var grid = dialog.FindControl<DataGrid>("TransactionsGrid");
            grid.ContextMenu.Open(grid);
            await Task.Delay(50);
            var clear = (MenuItem)grid.ContextMenu.Items[0];
            check(clear.Command != null && clear.Command.CanExecute(null),
                "The monitor context menu binds the clear-history command after a transaction completes");
            clear.Command.Execute(null);
            grid.ContextMenu.Close();
            await Task.Delay(50);
            check(!viewModel.Transactions.Any(entry => !entry.IsCurrent)
                && viewModel.ActiveTransactionCount == baseline,
                "Clear history removes inactive transaction rows while preserving the active count");
            ClickOptionsButton(dialog, "BackButton");
            var closedCount = viewModel.Transactions.Count;
            var later = FlowBlox.Core.Provider.FlowBloxRegistryProvider.OpenTransaction(target: new object());
            FlowBlox.Core.Provider.FlowBloxRegistryProvider.CancelTransaction(later);
            await Task.Delay(50);
            check(!dialog.IsVisible && viewModel.Transactions.Count == closedCount,
                "Closing the native monitor detaches registry events and prevents stale model refreshes");
        }
        finally
        {
            if (!cancelled)
                FlowBlox.Core.Provider.FlowBloxRegistryProvider.CancelTransaction(transaction);
            dialog.Close();
        }
    }
}
