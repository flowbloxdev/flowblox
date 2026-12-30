using AvaloniaEdit;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.UICore.Avalonia.Factory.Adapter;

/// <summary>
/// Applies atomic insertion while retaining native document undo history.
/// </summary>
public sealed class AvaloniaEditAdapter(TextEditor editor) : IPropertyTextEditor
{
    public string Text
    {
        get => editor.Text;
        set
        {
            if (!editor.IsReadOnly)
                editor.Document.Replace(0, editor.Document.TextLength, value ?? string.Empty);
        }
    }

    public int SelectionStart { get => editor.SelectionStart; set => editor.SelectionStart = value; }
    public int SelectionLength { get => editor.SelectionLength; set => editor.SelectionLength = value; }
    public void Focus() => editor.TextArea.Focus();
}
