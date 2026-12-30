using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using NativeOptionsWindow = FlowBlox.UICore.Avalonia.Views.OptionsWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out System.Drawing.Point point);

    [DllImport("user32.dll", EntryPoint = "WindowFromPoint")]
    private static extern IntPtr OptionsWindowFromPoint(System.Drawing.Point point);

    [DllImport("user32.dll", EntryPoint = "ScreenToClient")]
    private static extern bool OptionsScreenToClient(IntPtr window, ref System.Drawing.Point point);

    [DllImport("user32.dll", EntryPoint = "IsWindowEnabled")]
    private static extern bool OptionsIsWindowEnabled(IntPtr window);

    // Workflow 1: the real menu route, creation, validation, placeholders, Apply and filtering.
    private async Task CheckNativeOptionsEditAsync(Action<bool, string> check, string directory)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        foreach (var name in options.OptionCollection.Keys.Where(name => name.StartsWith("Migration.")).ToArray())
            options.OptionCollection.Remove(name);
        options.OptionCollection["Migration.Reference"] = new OptionElement
        {
            Name = "Migration.Reference",
            PersistentValue = "synthetic reference",
            IsPlaceholderEnabled = true
        };
        var optionsText = FlowBloxResourceUtil.GetLocalizedString("AppWindow_itmOptions_Text",
            typeof(AvaloniaDesktop.Resources.FlowBloxMainUITexts));
        _window.Menus.SelectMany(menu => menu.DropDownItems)
            .Single(entry => entry.Text == optionsText)
            .Execute(null);
        var window = (NativeOptionsWindow)await WaitForOptionsChildAsync(_window);
        await Task.Delay(150);
        try
        {
            check(window.Owner == _window && !window.FindControl<Button>("ApplyButton").IsEffectivelyEnabled,
                "Options menu opens the native owned window with Apply disabled before editing");
            CheckOptionsChevronHitArea(window, check);
            ClickOptionsButton(window, "AddButton");
            var prompt = await WaitForOptionsChildAsync(window);
            check(FindOptionsControl<TextBox>(prompt, "OptionNameInput").IsFocused,
                "The owned name prompt initially focuses its native text input");
            FindOptionsControl<TextBox>(prompt, "OptionNameInput").Text = "Migration.Edit";
            ClickOptionsButton(prompt, "AcceptButton");
            await Task.Delay(100);
            check(window.ViewModel.Name == "Migration.Edit"
                && ReferenceEquals(window.FindControl<TreeView>("OptionsTreeView").SelectedItem, window.ViewModel.SelectedNode),
                "Adding an option selects and expands its tree path using the existing options logic");

            var apply = window.FindControl<Button>("ApplyButton");
            var name = window.FindControl<TextBox>("NameTextBox");
            name.Text = " ";
            await Task.Delay(40);
            check(apply.IsEffectivelyEnabled, "Editing details enables Apply through explicit command invalidation");
            InvokeOptionsButton(apply);
            var error = await WaitForOptionsChildAsync(window);
            ClickOptionsButton(error, "AcceptButton");
            check(window.ViewModel.IsDirty && options.HasOption("Migration.Edit"),
                "An invalid name leaves the draft editable and preserves the option identity");
            name.Text = "Migration.Edited";
            var value = window.FindControl<TextBox>("ValueTextBox");
            value.Text = "before after";
            value.SelectionStart = 7;
            value.SelectionEnd = 12;
            ClickOptionsButton(window, "PlaceholderButton");
            var picker = await WaitForOptionsChildAsync(window);
            var choices = FindOptionsControl<ComboBox>(picker, "PlaceholderChoices");
            choices.SelectedItem = options.GetOption("Migration.Reference");
            ClickOptionsButton(picker, "AcceptButton");
            await Task.Delay(40);
            check(value.Text == "before $Options::Migration.Reference" && window.ViewModel.Value == value.Text && value.IsFocused,
                "Native placeholder selection replaces selected text and updates the bound draft");
            InvokeOptionsButton(apply);
            await Task.Delay(40);
            check(!apply.IsEffectivelyEnabled && !options.HasOption("Migration.Edit") && options.HasOption("Migration.Edited")
                && File.ReadAllText(GlobalPaths.GlobalConfigurationXml).Contains("Migration.Edited"),
                "Apply renames and persists the option once and restores the disabled state");
            window.FindControl<TextBox>("FilterTextBox").Text = "migration.edited";
            await Task.Delay(80);
            check(window.ViewModel.OptionNodes.Count == 1 && window.ViewModel.IsOptionSelected,
                "Case-insensitive filtering retains the edited option selection");
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-options-edit.png"));
            CheckOptionsButtonPresentation(window, check);
            await CaptureWpfOptionsBaselineAsync(window, options.GetOption("Migration.Edited"), directory, check);
        }
        finally
        {
            await CloseNativeOptionsAsync(window);
        }
    }

    // Workflow 2: type-specific editors, metadata protection, dirty-close cancellation and reset cancellation.
    private async Task CheckNativeOptionsInputTypesAsync(Action<bool, string> check, string directory)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        var option = options.GetOption("Migration.Edited");
        var window = new NativeOptionsWindow(option);
        var lifetime = window.ShowDialog(_window);
        await Task.Delay(100);
        try
        {
            var type = window.FindControl<ComboBox>("TypeComboBox");
            type.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, OptionElement.OptionType.Boolean);
            var toggle = window.FindControl<ToggleSwitch>("BooleanSwitch");
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            await Task.Delay(40);
            check(toggle.IsVisible && !window.FindControl<TextBox>("ValueTextBox").IsEffectivelyVisible,
                "Selecting Boolean uses the native toggle and hides the text editor");
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            await Task.Delay(50);
            check(option.Type == OptionElement.OptionType.Boolean && option.PersistentValue == "true",
                "Applying the Boolean editor persists its canonical value through the shared view model");
            type.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, OptionElement.OptionType.Password);
            var password = window.FindControl<TextBox>("ValuePasswordBox");
            password.Text = "synthetic persisted secret";
            await Task.Delay(40);
            check(password.IsVisible && password.PasswordChar != '\0' && window.ViewModel.Value == password.Text,
                "Password input stays masked and updates the draft without a PasswordBox synchronization adapter");
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            await Task.Delay(50);
            check(option.PersistentValue == "synthetic persisted secret"
                && !File.ReadAllText(GlobalPaths.GlobalConfigurationXml).Contains("synthetic persisted secret"),
                "Applying a password preserves the existing protected-storage round trip without plaintext persistence");
            password.Text = "synthetic unsaved secret";
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-options-password.png"));
            window.Close();
            var confirmation = await WaitForOptionsChildAsync(window);
            check(confirmation is AvaloniaDesktop.Dialogs.MessageBoxWindow && confirmation.Owner == window,
                "Dirty-close confirmation reuses the asynchronous application message service with the options window as owner");
            SaveNativeOptionsImage(confirmation, Path.Combine(directory, "native-options-confirmation.png"));
            ClickOptionsButton(confirmation, "CancelButton");
            await Task.Delay(40);
            check(window.IsVisible && window.ViewModel.IsDirty,
                "Cancelling dirty close retains the password draft and window lifetime");
            window.Close();
            confirmation = await WaitForOptionsChildAsync(window);
            ClickOptionsButton(confirmation, "AcceptButton");
            await lifetime.WaitAsync(TimeSpan.FromSeconds(5));
            check(option.Type == OptionElement.OptionType.Password && option.PersistentValue == "synthetic persisted secret",
                "Confirming dirty close discards the draft and preserves the last applied value");
        }
        finally
        {
            await CloseNativeOptionsAsync(window);
        }

        var systemOption = options.GetOption("UI.Culture");
        var protectedWindow = new NativeOptionsWindow(systemOption);
        var protectedLifetime = protectedWindow.ShowDialog(_window);
        await Task.Delay(100);
        check(protectedWindow.FindControl<TextBox>("NameTextBox").IsReadOnly
            && !protectedWindow.FindControl<ComboBox>("TypeComboBox").IsEnabled
            && !protectedWindow.FindControl<Button>("DeleteButton").IsEffectivelyEnabled,
            "System options protect name and type metadata and disable Delete");
        ClickOptionsButton(protectedWindow, "ResetButton");
        var reset = await WaitForOptionsChildAsync(protectedWindow);
        ClickOptionsButton(reset, "CancelButton");
        check(options.HasOption("Migration.Edited"), "Cancelling reset leaves configured options intact");
        ClickOptionsButton(protectedWindow, "ResetButton");
        reset = await WaitForOptionsChildAsync(protectedWindow);
        ClickOptionsButton(reset, "AcceptButton");
        await Task.Delay(50);
        check(!protectedWindow.ViewModel.IsOptionSelected && options.HasOption("Migration.Edited"),
            "Confirmed reset restores defaults, clears the detail selection and retains custom options");
        protectedWindow.Close();
        await protectedLifetime.WaitAsync(TimeSpan.FromSeconds(5));

        var deleteWindow = new NativeOptionsWindow(option);
        var deleteLifetime = deleteWindow.ShowDialog(_window);
        await Task.Delay(100);
        InvokeOptionsButton(deleteWindow.FindControl<Button>("DeleteButton"));
        await Task.Delay(50);
        check(!options.HasOption("Migration.Edited") && !deleteWindow.ViewModel.IsOptionSelected
            && !File.ReadAllText(GlobalPaths.GlobalConfigurationXml).Contains("Migration.Edited"),
            "Deleting a custom option clears selection and removes its persisted entry");
        try
        {
            await CheckOptionsPointerHoverAsync(deleteWindow, directory, check);
        }
        finally
        {
            deleteWindow.Close();
            await deleteLifetime.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private static void ClickOptionsButton(Window window, string name)
    {
        if (window is AvaloniaDesktop.Dialogs.MessageBoxWindow)
            name = name == "AcceptButton" ? "Affirmative" : name == "CancelButton" ? "Negative" : name;
        FindOptionsControl<Button>(window, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void CheckOptionsButtonPresentation(
        NativeOptionsWindow window,
        Action<bool, string> check)
    {
        var apply = window.FindControl<Button>("ApplyButton");
        var back = window.FindControl<Button>("BackButton");
        var applyIcon = apply.GetVisualDescendants().OfType<Image>().Single();
        var backIcon = back.GetVisualDescendants().OfType<Image>().Single();
        var applyOrigin = apply.TranslatePoint(default, window).Value;
        var backOrigin = back.TranslatePoint(default, window).Value;
        check(Math.Abs(applyOrigin.X - backOrigin.X) < 0.5
            && Math.Abs(apply.Bounds.Width - back.Bounds.Width) < 0.5
            && applyOrigin.Y < backOrigin.Y
            && Math.Abs(applyIcon.TranslatePoint(default, window).Value.X - backIcon.TranslatePoint(default, window).Value.X) < 0.5,
            "Apply and Back share a width and align their left icons in one vertical action column");
        check(applyIcon.Source is global::Avalonia.Media.DrawingImage
            && backIcon.Source is global::Avalonia.Media.DrawingImage
            && applyIcon.Bounds.Width == 16 && backIcon.Bounds.Width == 16,
            "Shared action SVGs render as native scalable DrawingImages at the standard icon size");

    }

    private static async Task CheckOptionsPointerHoverAsync(NativeOptionsWindow window, string directory, Action<bool, string> check)
    {
        var apply = window.FindControl<Button>("ApplyButton");
        var back = window.FindControl<Button>("BackButton");
        var backOrigin = back.TranslatePoint(default, window).Value;
        GetCursorPos(out var previousPointer);
        try
        {
            var neutralPoint = window.PointToScreen(new Point(8, 8));
            SetCursorPos(neutralPoint.X, neutralPoint.Y);
            await Task.Delay(100);
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-options-buttons.png"));
            var presenter = back.GetVisualDescendants().OfType<ContentPresenter>()
                .Single(control => control.Name == "PART_ContentPresenter");
            var normalColor = ((global::Avalonia.Media.ISolidColorBrush)presenter.Background).Color;
            var hoverPoint = back.PointToScreen(new Point(back.Bounds.Width / 2, back.Bounds.Height / 2));
            var movedPointer = SetCursorPos(hoverPoint.X, hoverPoint.Y);
            await Task.Delay(150);
            var readPointer = GetCursorPos(out var actualPointer);
            var nativeClientPoint = actualPointer;
            var nativeHandle = window.TryGetPlatformHandle().Handle;
            OptionsScreenToClient(nativeHandle, ref nativeClientPoint);
            var hit = window.InputHitTest(new Point(nativeClientPoint.X / window.RenderScaling, nativeClientPoint.Y / window.RenderScaling));
            File.WriteAllText(Path.Combine(directory, "native-options-pointer.txt"),
                $"Expected window={nativeHandle}; under pointer={OptionsWindowFromPoint(actualPointer)}; nativeEnabled={OptionsIsWindowEnabled(nativeHandle)}; nativeClient={nativeClientPoint}; backOrigin={backOrigin}; backBounds={back.Bounds}; hit={hit}; applyOver={apply.IsPointerOver}");
            var hoverColor = ((global::Avalonia.Media.ISolidColorBrush)presenter.Background).Color;
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-options-hover.png"));
            check(back.IsPointerOver && hoverColor != normalColor
                && hoverColor == global::Avalonia.Media.Color.Parse("#D4E5F5"),
                $"A real pointer hover changes the light default button surface to the shared LightBlue hover color (over={back.IsPointerOver}, normal={normalColor}, hover={hoverColor}, move={movedPointer}, read={readPointer}, requested={hoverPoint}, actual={actualPointer.X}/{actualPointer.Y}, window={window.Position}, scale={window.RenderScaling}, work={window.Screens.ScreenFromWindow(window)?.WorkingArea}, active={window.IsActive}, enabled={window.IsEnabled})");
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-options-hover.png"));
        }
        finally
        {
            SetCursorPos(previousPointer.X, previousPointer.Y);
        }
    }

    private static void InvokeOptionsButton(Button button)
    {
        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
    }

    private static void CheckOptionsChevronHitArea(NativeOptionsWindow window, Action<bool, string> check)
    {
        var chevron = window.FindControl<TreeView>("OptionsTreeView")
            .GetVisualDescendants().OfType<ToggleButton>()
            .First(button => button.Name == "PART_ExpandCollapseChevron");
        var glyph = chevron.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>()
            .Single(path => path.Name == "ChevronPath");
        var cornerHit = chevron.InputHitTest(new Point(1, 1)) as Visual;
        check(chevron.Bounds.Width >= 20 && chevron.Bounds.Height >= 20
            && glyph.Bounds.Width <= 12 && glyph.Bounds.Height <= 12
            && cornerHit != null && (ReferenceEquals(cornerHit, chevron) || cornerHit.GetVisualAncestors().Contains(chevron)),
            "Tree expansion preserves the 12-DIP glyph and hits the transparent corner of its 20-DIP control");
    }

    private static async Task CloseNativeOptionsAsync(NativeOptionsWindow window)
    {
        if (!window.IsVisible)
            return;

        foreach (var child in window.OwnedWindows.ToArray())
            child.Close();
        window.Close();
        if (window.ViewModel.IsDirty && window.IsVisible)
        {
            var confirmation = await WaitForOptionsChildAsync(window);
            ClickOptionsButton(confirmation, "AcceptButton");
        }
    }

    private static async Task CaptureWpfOptionsBaselineAsync(
        Window owner,
        OptionElement option,
        string directory,
        Action<bool, string> check)
    {
        var baseline = new FlowBlox.UICore.Views.OptionsWindow(option);
        new System.Windows.Interop.WindowInteropHelper(baseline)
        {
            Owner = owner.TryGetPlatformHandle().Handle
        };
        baseline.Show();
        try
        {
            await Task.Delay(150);
            var viewModel = (FlowBlox.UICore.ViewModels.Options.OptionsWindowViewModel)baseline.DataContext;
            check(viewModel.Name == option.Name && viewModel.Value == option.PersistentValue
                && !viewModel.SaveCommand.CanExecute(null),
                "The retained WPF options view uses the same draft and command logic for the synthetic baseline");
            baseline.UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)baseline.ActualWidth,
                (int)baseline.ActualHeight,
                96,
                96,
                System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(baseline);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var output = File.Create(Path.Combine(directory, "wpf-options-baseline.png"));
            encoder.Save(output);
        }
        finally
        {
            baseline.Close();
        }
    }

    private static T FindOptionsControl<T>(Window window, string name) where T : Control
    {
        return window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
    }

    private static async Task<Window> WaitForOptionsChildAsync(Window owner)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var dialog = owner.OwnedWindows.SingleOrDefault();
            if (dialog != null)
            {
                await Task.Delay(50);
                return dialog;
            }
            await Task.Delay(25);
        }
        throw new TimeoutException("The expected native options child window did not open.");
    }

    private static void SaveNativeOptionsImage(Window window, string path)
    {
        using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(window.ClientSize, 1), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
    }
}
