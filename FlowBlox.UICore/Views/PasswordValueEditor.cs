using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Uses native password rendering; revealing changes only local presentation, never field metadata.
/// </summary>
public sealed class PasswordValueEditor : TextBox
{
    private readonly ToggleButton _mask;
    protected override Type StyleKeyOverride => typeof(TextBox);

    public PasswordValueEditor()
    {
        var tooltip = FlowBloxResourceUtil.GetLocalizedString("ShowValue", typeof(VaultTexts));
        _mask = new ToggleButton
        {
            Classes = { "icon-action" },
            Content = ActionImage.Create("FlowBlox.Image.PasswordVisibility"),
            IsChecked = true,
            MinWidth = 26,
            MinHeight = 26,
            Padding = new Thickness(4),
            Margin = new Thickness(4, 0, 0, 0),
            IsVisible = false
        };
        AutomationProperties.SetName(_mask, tooltip);
        ToolTip.SetTip(_mask, tooltip);
        _mask.IsCheckedChanged += (_, _) => SetCurrentValue(RevealPasswordProperty, _mask.IsChecked != true);
        InnerRightContent = _mask;
        PasswordChar = '\u25cf';
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != PasswordCharProperty || _mask == null)
            return;

        _mask.IsVisible = PasswordChar != '\0';
        _mask.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        SetCurrentValue(RevealPasswordProperty, false);
    }
}
