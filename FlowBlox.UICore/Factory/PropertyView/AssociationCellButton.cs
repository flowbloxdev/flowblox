using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Retains the grid's single Create/Edit association action and follows referenced names.
/// </summary>
public sealed class AssociationCellButton : ContentControl
{
    protected override Type StyleKeyOverride => typeof(ContentControl);
    private readonly PropertyEditorDescriptor _editor;
    private readonly PropertyObjectOperations _objects;
    private readonly PropertyOperationButton _button;

    public AssociationCellButton(PropertyEditorDescriptor editor)
    {
        _editor = editor;
        _objects = new PropertyObjectOperations(editor);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _button = new PropertyOperationButton(editor, "Create", PropertyCollectionTexts.Get("Buttons_Add"),
            InvokeAsync, () => editor.Value.Value != null || _objects.CanMutate)
        {
            Name = "PropertyAction_Association",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        Content = _button;
        Refresh();
    }

    private async Task InvokeAsync()
    {
        if (_editor.Value.Value != null)
            await _objects.EditAsync(_editor.Value.Value);
        else
        {
            var value = await _objects.CreateAsync(_editor.Property.PropertyType, editFirst: true);
            if (value != null && _objects.CanMutate)
                _editor.Value.Value = value;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _editor.Value.PropertyChanged += Changed;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _editor.Value.PropertyChanged -= Changed;
        base.OnDetachedFromVisualTree(args);
    }

    private void Changed(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(_editor.Value.Value) or nameof(_editor.Value.Text))
            Refresh();
    }

    private void Refresh()
    {
        var hasValue = _editor.Value.Value != null;
        var action = hasValue ? "Edit" : "Create";
        _button.Classes.Set("edit", hasValue);
        _button.Classes.Set("create", !hasValue);
        var label = PropertyCollectionTexts.Get(hasValue ? "Buttons_Edit" : "Buttons_Add");
        ToolTip.SetTip(_button, label);
        AutomationProperties.SetName(_button, label);
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(ActionImage.Create("FlowBlox.Image." + (hasValue ? "Edit" : "AddObject"), 14));
        content.Children.Add(new TextBlock
        {
            Text = hasValue ? _editor.Value.Text : PropertyCollectionTexts.Get("Buttons_Add"),
            VerticalAlignment = VerticalAlignment.Center
        });
        _button.Content = content;
    }
}
