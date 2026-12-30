using System.Reflection;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Follows a recycled cell's DataContext while keeping each row's draft in the collection model.
/// </summary>
public sealed class PropertyGridCell : ContentControl
{
    private readonly PropertyCollectionEditorModel _model;
    private readonly PropertyInfo _property;
    private object? _item;

    protected override Type StyleKeyOverride => typeof(ContentControl);

    public PropertyGridCell(PropertyCollectionEditorModel model, PropertyInfo property)
    {
        _model = model;
        _property = property;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        DataContextChanged += (_, _) => RefreshEditor();
    }

    private void RefreshEditor()
    {
        if (ReferenceEquals(_item, DataContext))
            return;
        _item = DataContext;
        if (_item == null || !_model.ItemType.IsInstanceOfType(_item))
        {
            Content = null;
            return;
        }
        var editor = _model.GetCellEditor(_item, _property);
        var host = new PropertyEditorHost(editor, associationButton: true);
        host.Bind(IsEnabledProperty, new Binding(nameof(editor.State.IsEnabled)) { Source = editor.State });
        host.Bind(IsVisibleProperty, new Binding(nameof(editor.State.IsActive)) { Source = editor.State });
        Content = host;
    }
}
