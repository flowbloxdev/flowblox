using Avalonia.Controls;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.PropertyView;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Allows placeholder replacement when a native selection-only editor has no text caret.
/// </summary>
public sealed class PropertyValueTextEditor(PropertyEditorValue value, Control control) : IPropertyTextEditor
{
    private readonly PropertyEditorValue _value = value;
    public string Text
    {
        get => _value.Text;
        set => _value.Text = value;
    }

    public int SelectionStart { get; set; }
    public int SelectionLength { get; set; } = value.Text.Length;
    public void Focus() => control.Focus();
}
