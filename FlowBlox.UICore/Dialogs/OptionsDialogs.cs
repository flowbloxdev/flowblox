using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Enums;

namespace FlowBlox.UICore.Avalonia.Dialogs;

/// <summary>
/// Small native option prompts. All windows remain asynchronous and owned by the options window.
/// </summary>
internal sealed class OptionsDialogs
{
    public async Task<string?> EnterNameAsync(Window owner)
    {
        var input = new TextBox { Name = "OptionNameInput" };
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = OptionsTexts.Get("AddOption_Description") });
        content.Children.Add(input);
        var dialog = CreateDialog(content);
        dialog.Opened += (_, _) => input.Focus();
        return await dialog.ShowDialog<bool>(owner) ? input.Text : null;
    }

    public async Task<bool> ConfirmAsync(string message)
    {
        var result = await Messages.ShowMessageBoxAsync(message, OptionsTexts.Get("Title"), FlowBloxMessageBoxTypes.Question);
        return result == FlowBloxMessageBoxDialogResult.Yes;
    }

    public async Task ShowErrorAsync(string message)
    {
        await Messages.ShowMessageBoxAsync(message, OptionsTexts.Get("Title"), FlowBloxMessageBoxTypes.Error);
    }

    private static IFlowBloxMessageBoxService Messages =>
        FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>();

    public async Task<OptionElement?> SelectPlaceholderAsync(Window owner, string currentOptionName)
    {
        var options = FlowBloxOptions.GetOptionInstance()
            .GetOptions()
            .Where(option => option.IsPlaceholderEnabled)
            .Where(option => !string.Equals(option.Name, currentOptionName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        // The native ComboBox provides selection, keyboard navigation and text search.
        var choices = new ComboBox
        {
            Name = "PlaceholderChoices",
            ItemsSource = options,
            DisplayMemberBinding = new global::Avalonia.Data.Binding(nameof(OptionElement.Name)),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var dialog = CreateDialog(choices);
        return await dialog.ShowDialog<bool>(owner) ? choices.SelectedItem as OptionElement : null;
    }

    private static Window CreateDialog(Control content)
    {
        var dialog = new Window
        {
            Title = OptionsTexts.Get("Title"),
            Width = 480,
            MinWidth = 360,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            RequestedThemeVariant = ThemeVariant.Light
        };
        dialog.Styles.Add(new StyleInclude(new Uri("avares://FlowBlox.UICore.Avalonia"))
        {
            Source = new Uri("avares://FlowBlox.UICore.Avalonia/Styles/FlowBloxTheme.axaml")
        });
        dialog.Classes.Add("flowblox-dialog");
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0)
        };
        var accept = new Button
        {
            Name = "AcceptButton",
            Content = OptionsTexts.Get("Button_Apply"),
            IsDefault = true
        };
        accept.Classes.Add("dialog-action");
        accept.Classes.Add("apply");
        accept.Click += (_, _) => dialog.Close(true);
        buttons.Children.Add(accept);
        var cancel = new Button
        {
            Name = "CancelButton",
            Content = OptionsTexts.Get("Button_Back"),
            IsCancel = true
        };
        cancel.Classes.Add("dialog-action");
        cancel.Classes.Add("back");
        cancel.Click += (_, _) => dialog.Close(false);
        buttons.Children.Add(cancel);

        var layout = new StackPanel { Margin = new Thickness(20) };
        layout.Children.Add(content);
        layout.Children.Add(buttons);
        dialog.Content = layout;
        return dialog;
    }
}
