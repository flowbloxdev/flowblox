using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using FlowBlox.Core.Attributes;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Owns the visual lifetime of one generated native editor.
/// </summary>
public sealed class PropertyEditorHost : ContentControl
{
    private readonly PropertyEditorDescriptor _editor;
    private Control? _input;
    private readonly bool _associationButton;
    public PropertyEditorDescriptor Editor => _editor;

    public PropertyEditorHost(PropertyEditorDescriptor editor, bool associationButton = false)
    {
        _editor = editor;
        _associationButton = associationButton;
        Name = "Editor_" + editor.Property.Name;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Rebuild();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _editor.Value.ModelRefreshed += OnModelRefreshed;
        OnModelRefreshed(this, EventArgs.Empty);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _editor.Value.ModelRefreshed -= OnModelRefreshed;
        base.OnDetachedFromVisualTree(args);
    }

    private void OnModelRefreshed(object? sender, EventArgs args)
    {
        if (_editor.IsDisposed)
            return;
        if (_input is TextBox textBox)
            ScalarControlFactory.ApplyTextSettings(textBox, _editor, _editor.Property.GetCustomAttribute<FlowBloxTextBoxAttribute>());
        else if (_input is AvaloniaEditTextBoxFactory code)
            code.RefreshSettings();
        else if (_input is Control control && _input is not AssociationControlFactory && _input is not AssociationCellButton && _input is not CollectionControlFactory && _input is not ListViewSplitModeFactory)
            control.IsEnabled = !_editor.IsReadOnly;
    }

    private void Rebuild()
    {
        if (_editor.Factory == UIFactory.Association && _associationButton)
            _input = new AssociationCellButton(_editor);
        else if (_editor.Factory == UIFactory.Association)
            _input = new AssociationControlFactory(_editor);
        else if (_editor.Factory == UIFactory.ListViewSplitMode)
            _input = new ListViewSplitModeFactory(_editor) { MinHeight = 250, Height = 400 };
        else if (_editor.Factory is UIFactory.GridView or UIFactory.ListView)
            _input = new CollectionControlFactory(_editor) { MinHeight = 150, Height = 280 };
        else if (_editor.Factory == UIFactory.ComboBox)
            _input = ComboBoxControlFactory.Create(_editor);
        else if (ScalarControlFactory.Supports(_editor.Property.PropertyType))
            _input = ScalarControlFactory.Create(_editor);
        else
            throw new NotSupportedException($"Native property editor '{_editor.Factory}' for {_editor.Property.DeclaringType?.FullName}.{_editor.Property.Name} is not available yet.");
        Control presented = _input;
        var text = _editor.Property.GetCustomAttribute<FlowBloxTextBoxAttribute>();
        if (_editor.Factory is UIFactory.GridView or UIFactory.ListView or UIFactory.ListViewSplitMode
            || text?.MultiLine == true || !string.IsNullOrWhiteSpace(text?.IsMultilineMember))
            presented = new ResizableControlContainer(_input, _editor);
        Content = _editor.Factory is UIFactory.Association or UIFactory.GridView or UIFactory.ListView or UIFactory.ListViewSplitMode
            ? presented : new PropertyEditorActions(presented, _editor);
    }
}
