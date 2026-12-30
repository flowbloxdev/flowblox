using Avalonia.Controls;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Exposes native text selection to the existing framework-free insertion contract.
/// </summary>
public sealed class PropertyTextEditor(TextBox textBox) : IPropertyTextEditor
{
    public string Text
    {
        get => textBox.Text ?? string.Empty;
        set => textBox.Text = value;
    }

    public int SelectionStart
    {
        get => Math.Min(textBox.SelectionStart, textBox.SelectionEnd);
        set => textBox.SelectionStart = value;
    }

    public int SelectionLength
    {
        get => Math.Abs(textBox.SelectionEnd - textBox.SelectionStart);
        set => textBox.SelectionEnd = textBox.SelectionStart + value;
    }

    public void Focus() => textBox.Focus();
}
