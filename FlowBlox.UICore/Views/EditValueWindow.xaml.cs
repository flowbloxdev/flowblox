using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.Controls;
using FlowBlox.UICore.Interfaces;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Util.Resources;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EditValueWindowResources = FlowBlox.UICore.Resources.EditValueWindow;

namespace FlowBlox.UICore.Views
{
    public partial class EditValueWindow : MetroWindow
    {
        private string _value = string.Empty;
        private int _selectionStart;
        private int _selectionLength;

        public EditValueWindow(string value, bool isRegex, bool isMultiline)
            : this(isRegex, isMultiline)
        {
            Title = FlowBloxResourceUtil.GetLocalizedString("TitleEditValue", typeof(EditValueWindowResources));
            HeaderIcon.Kind = MahApps.Metro.IconPacks.PackIconMaterialKind.PencilOutline;
            ValueTextBox.Text = value ?? string.Empty;
        }

        public EditValueWindow(bool isRegex, bool isMultiline)
        {
            InitializeComponent();

            Title = FlowBloxResourceUtil.GetLocalizedString("TitleCreateValue", typeof(EditValueWindowResources));
            SuggestionsSelector.SelectionChanged += (_, _) => ValueTextBox.Text = SuggestionsSelector.SelectedValue as string ?? string.Empty;

            MaskRegexCheckBox.Visibility = isRegex ? Visibility.Visible : Visibility.Collapsed;
            MaskRegexCheckBox.IsChecked = isRegex;
            ApplyInputModeLayout(isMultiline);

            _selectionStart = 0;
            _selectionLength = 0;
        }

        private void ApplyInputModeLayout(bool isMultiline)
        {
            ValueTextBox.AcceptsReturn = isMultiline;
            ValueTextBox.TextWrapping = isMultiline ? TextWrapping.Wrap : TextWrapping.NoWrap;
            ValueTextBox.VerticalScrollBarVisibility = isMultiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            ValueTextBox.HorizontalScrollBarVisibility = isMultiline ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            ValueTextBox.Height = isMultiline ? 180 : 32;
            Height = isMultiline ? 490 : 290;
        }

        public string GetValue() => _value;

        public bool IsMaskedRegexString() => MaskRegexCheckBox.IsChecked == true;

        public string Description
        {
            get => DescriptionTextBlock.Text;
            set => DescriptionTextBlock.Text = value;
        }

        public int SelectionStart
        {
            get => _selectionStart;
            set => _selectionStart = value;
        }

        public int SelectionLength
        {
            get => _selectionLength;
            set => _selectionLength = value;
        }

        public void SetSuggestions(List<string> suggestions, bool allowUserEdit)
        {
            ValueTextBox.Visibility = allowUserEdit ? Visibility.Visible : Visibility.Collapsed;
            SuggestionsSelector.Visibility = Visibility.Visible;
            SuggestionsSelector.IsSuggestion = allowUserEdit;
            System.Windows.Controls.Grid.SetRow(SuggestionsSelector, allowUserEdit ? 1 : 0);
            SuggestionsSelector.Margin = allowUserEdit ? new Thickness(0, 4, 0, 0) : new Thickness(0);
            SuggestionsSelector.ItemsSource = (suggestions ?? [])
                .Select(value => new SelectionDropDown.Item(value, value, null))
                .ToList();
            var currentValue = ValueTextBox.Text;
            SuggestionsSelector.SelectedValue = allowUserEdit || suggestions?.Contains(currentValue) == true
                ? currentValue
                : null;
        }

        public void SetHeader(string header)
        {
            DescriptionTextBlock.Text = header;
        }

        public void SetParameterName(string parameterName)
        {
            ParameterValueTextBlock.Text = parameterName;
            ParameterLabel.Visibility = Visibility.Visible;
            ParameterValueTextBlock.Visibility = Visibility.Visible;
        }

        public void SetMode(EditMode mode)
        {
            if (mode == EditMode.Developer)
            {
                ValueTextBox.FontFamily = new System.Windows.Media.FontFamily("JetBrains Mono");
                SuggestionsSelector.FontFamily = new System.Windows.Media.FontFamily("JetBrains Mono");
            }
            else
            {
                ValueTextBox.ClearValue(TextBox.FontFamilyProperty);
                SuggestionsSelector.ClearValue(Control.FontFamilyProperty);
            }
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            FocusAndApplySelection();
        }

        private void FocusAndApplySelection()
        {
            if (ValueTextBox.Visibility == Visibility.Visible)
            {
                ValueTextBox.Focus();
                Keyboard.Focus(ValueTextBox);
                ValueTextBox.SelectionStart = Math.Max(0, Math.Min(_selectionStart, ValueTextBox.Text.Length));
                ValueTextBox.SelectionLength = Math.Max(0, Math.Min(_selectionLength, ValueTextBox.Text.Length - ValueTextBox.SelectionStart));
                return;
            }

            SuggestionsSelector.Focus();
            Keyboard.Focus(SuggestionsSelector);
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var value = ValueTextBox.Visibility == Visibility.Visible
                ? ValueTextBox.Text
                : SuggestionsSelector.SelectedValue as string;

            if (string.IsNullOrWhiteSpace(value))
            {
                FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBox(
                    FlowBloxResourceUtil.GetLocalizedString("ValidationErrorMessage", typeof(EditValueWindowResources)),
                    FlowBloxResourceUtil.GetLocalizedString("ValidationErrorTitle", typeof(EditValueWindowResources)),
                    FlowBloxMessageBoxTypes.Information);
                return;
            }

            _value = value;
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ValueInput_Changed(object sender, RoutedEventArgs e)
        {
            if (SuggestionsSelector != null && ValueTextBox.Visibility == Visibility.Visible)
                SuggestionsSelector.SelectedValue = ValueTextBox.Text;
            if (SaveButton != null)
                SaveButton.IsEnabled = true;
        }
    }
}
