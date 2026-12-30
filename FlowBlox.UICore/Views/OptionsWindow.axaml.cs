using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Provider.Placeholders;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Avalonia.Dialogs;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels.Options;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class OptionsWindow : Window
{
    private readonly OptionsDialogs _dialogs = new();
    private bool _closeConfirmed;
    private bool _closeConfirmationOpen;

    public OptionsWindow() : this(null)
    {
    }

    public OptionsWindow(OptionElement? selectedOption)
    {
        InitializeComponent();
        ViewModel = new OptionsWindowViewModel(selectedOption);
        DataContext = ViewModel;
        ViewModel.ErrorOccurred += ViewModel_ErrorOccurred;
    }

    public OptionsWindowViewModel ViewModel { get; }

    private async void AddButton_Click(object? sender, RoutedEventArgs args)
    {
        try
        {
            var name = await _dialogs.EnterNameAsync(this);
            var error = ViewModel.AddOption(name);
            if (!string.IsNullOrWhiteSpace(error))
                await _dialogs.ShowErrorAsync(error);
        }
        catch (Exception exception)
        {
            await ReportFailureAsync("Failed to add an option in the native options window.", exception);
        }
    }

    private async void ResetButton_Click(object? sender, RoutedEventArgs args)
    {
        try
        {
            if (await _dialogs.ConfirmAsync(OptionsTexts.Get("ResetOptions_Message")))
                ViewModel.ResetOptions();
        }
        catch (Exception exception)
        {
            await ReportFailureAsync("Failed to reset options in the native options window.", exception);
        }
    }

    private async void ViewModel_ErrorOccurred(object? sender, string message)
    {
        await _dialogs.ShowErrorAsync(message);
    }

    private async void PlaceholderButton_Click(object? sender, RoutedEventArgs args)
    {
        var selectedOption = await _dialogs.SelectPlaceholderAsync(this, ViewModel.Name);
        if (selectedOption == null)
            return;

        var placeholder = FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Options, selectedOption.Name);
        ValueTextBox.SelectedText = placeholder;
        ValueTextBox.Focus();
    }

    private void BackButton_Click(object? sender, RoutedEventArgs args) => Close();

    protected override async void OnClosing(WindowClosingEventArgs args)
    {
        if (_closeConfirmed || !ViewModel.IsDirty)
        {
            base.OnClosing(args);
            return;
        }

        args.Cancel = true;
        base.OnClosing(args);
        if (_closeConfirmationOpen)
            return;

        _closeConfirmationOpen = true;
        try
        {
            if (await _dialogs.ConfirmAsync(OptionsTexts.Get("CloseUnsavedChanges_Message")))
            {
                _closeConfirmed = true;
                Close();
            }
        }
        finally
        {
            _closeConfirmationOpen = false;
        }
    }

    protected override void OnClosed(EventArgs args)
    {
        ViewModel.ErrorOccurred -= ViewModel_ErrorOccurred;
        base.OnClosed(args);
    }

    private async Task ReportFailureAsync(string operation, Exception exception)
    {
        FlowBloxLogManager.Instance.GetLogger().Error(operation, exception);
        await _dialogs.ShowErrorAsync(exception.Message);
    }
}
