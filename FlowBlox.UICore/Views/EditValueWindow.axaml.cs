using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class EditValueWindow : Window
{
    private string _value = string.Empty;
    private bool _synchronizing;

    public EditValueWindow(bool isRegex, bool isMultiline) : this(string.Empty, isRegex, isMultiline)
    {
        Title = EditValueTexts.Get("TitleCreateValue");
        DescriptionText.IconResource = "FlowBlox.Image.Header.Plus";
    }

    public EditValueWindow(string value, bool isRegex, bool isMultiline)
    {
        InitializeComponent();
        Title = EditValueTexts.Get("TitleEditValue");
        ValueTextBox.Text = value ?? string.Empty;
        ValueTextBox.AcceptsReturn = isMultiline;
        ValueTextBox.TextWrapping = isMultiline ? TextWrapping.Wrap : TextWrapping.NoWrap;
        ValueTextBox.Height = isMultiline ? 180 : 32;
        Height = isMultiline ? 490 : 290;
        MaskRegex.IsVisible = isRegex;
        MaskRegex.IsChecked = isRegex;
        BackButton.Click += (_, _) => Close(false);
        SaveButton.Click += async (_, _) =>
        {
            var result = ValueTextBox.IsVisible ? ValueTextBox.Text : SuggestionsSelector.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(result))
            {
                await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
                    .ShowMessageBoxAsync(EditValueTexts.Get("ValidationErrorMessage"), EditValueTexts.Get("ValidationErrorTitle"), FlowBloxMessageBoxTypes.Information);
                return;
            }
            _value = result;
            Close(true);
        };
        SuggestionsSelector.SelectionChanged += (_, _) =>
        {
            if (!_synchronizing && SuggestionsSelector.SelectedItem is string selected)
                ValueTextBox.Text = selected;
        };
        Opened += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (!ValueTextBox.IsVisible)
            {
                SuggestionsSelector.Focus();
                return;
            }
            ValueTextBox.Focus();
            ValueTextBox.SelectionStart = Math.Clamp(SelectionStart, 0, ValueTextBox.Text?.Length ?? 0);
            ValueTextBox.SelectionEnd = Math.Clamp(SelectionStart + SelectionLength, ValueTextBox.SelectionStart, ValueTextBox.Text?.Length ?? 0);
        }, DispatcherPriority.Input);
    }

    public string Description
    {
        get => DescriptionText.Description ?? string.Empty;
        set => DescriptionText.Description = value;
    }

    public int SelectionStart { get; set; }
    public int SelectionLength { get; set; }
    public string GetValue() => _value;
    public bool IsMaskedRegexString() => MaskRegex.IsChecked == true;
    public void SetHeader(string header) => Description = header;

    public void SetSuggestions(List<string> suggestions, bool allowUserEdit)
    {
        _synchronizing = true;
        try
        {
            ValueTextBox.IsVisible = allowUserEdit;
            SuggestionsSelector.IsVisible = true;
            SuggestionsSelector.ItemsSource = suggestions;
            SuggestionsSelector.SelectedItem = suggestions.FirstOrDefault(value => value == ValueTextBox.Text);
        }
        finally
        {
            _synchronizing = false;
        }
    }

    public void SetMode(EditMode mode)
    {
        if (mode == EditMode.Developer)
        {
            ValueTextBox.FontFamily = new FontFamily("JetBrains Mono,monospace");
            SuggestionsSelector.FontFamily = ValueTextBox.FontFamily;
        }
        else
        {
            ValueTextBox.ClearValue(TextBox.FontFamilyProperty);
            SuggestionsSelector.ClearValue(ComboBox.FontFamilyProperty);
        }
    }

    public void SetParameterName(string parameterName)
    {
        ParameterText.Text = EditValueTexts.Get("LabelParameter") + " " + parameterName;
        ParameterText.IsVisible = true;
    }
}
