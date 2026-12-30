namespace FlowBlox.UICore.Shared.Interfaces;

/// <summary>
/// Gives field and snippet insertion access to text and selection independently of the UI framework.
/// </summary>
public interface IPropertyTextEditor
{
    string Text { get; set; }
    int SelectionStart { get; set; }
    int SelectionLength { get; set; }
    void Focus();
}
