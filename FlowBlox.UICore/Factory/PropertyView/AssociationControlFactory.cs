using System.Collections;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Provider;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Events;
using FlowBlox.UICore.PropertyView.Resolver;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Renders the original create/link/unlink/edit/delete contract with native controls.
/// </summary>
public sealed class AssociationControlFactory : Grid
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly PropertyObjectOperations _objects;

    public AssociationControlFactory(PropertyEditorDescriptor editor)
    {
        _editor = editor;
        _objects = new PropertyObjectOperations(editor);
        ColumnDefinitions = new("Auto,*,Auto");
        var icon = ActionImage.Create("FlowBlox.Image.ManagedGroup");
        icon.Margin = new global::Avalonia.Thickness(0, 0, 6, 0);
        Children.Add(icon);
        var value = new TextBox { IsReadOnly = true };
        value.Bind(TextBox.TextProperty, new Binding(nameof(editor.Value.Text)) { Source = editor.Value });
        SetColumn(value, 1);
        Children.Add(value);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new global::Avalonia.Thickness(4, 0, 0, 0) };
        SetColumn(actions, 2);
        Children.Add(actions);
        var operations = editor.Property.GetFlowBloxAssociationAttribute().Operations;
        if (operations.HasFlag(UIOperations.Create))
            actions.Children.Add(new PropertyOperationButton(editor, "Create", PropertyCollectionTexts.Get("Buttons_Add"), CreateAsync, () => _objects.CanMutate));
        if (operations.HasFlag(UIOperations.Link))
            actions.Children.Add(new PropertyOperationButton(editor, "Link", PropertyAssociationTexts.Get("SelectionDialog_Title"), LinkAsync,
                () => _objects.CanMutate && !FlowBloxRegistryProvider.IsCurrentlyDetached));
        if (operations.HasFlag(UIOperations.Unlink))
            actions.Children.Add(new PropertyOperationButton(editor, "Unlink", PropertyScalarTexts.Get("Unlink"), UnlinkAsync,
                () => _objects.CanMutate && editor.Value.Value != null && !FlowBloxRegistryProvider.IsCurrentlyDetached));
        if (operations.HasFlag(UIOperations.Edit))
            actions.Children.Add(new PropertyOperationButton(editor, "Edit", PropertyCollectionTexts.Get("Buttons_Edit"), EditAsync,
                () => editor.Value.Value != null));
        if (operations.HasFlag(UIOperations.Delete))
            actions.Children.Add(new PropertyOperationButton(editor, "Delete", PropertyCollectionTexts.Get("Buttons_Remove"), DeleteAsync,
                () => _objects.CanMutate && editor.Value.Value != null));
    }

    private async Task CreateAsync()
    {
        var instance = await _objects.CreateAsync(_editor.Property.PropertyType, editFirst: true);
        if (instance != null && _objects.CanMutate)
            _editor.Value.Value = instance;
    }

    private async Task LinkAsync()
    {
        var source = _editor.Property.GetFlowBloxItemsSourceAttribute();
        var resolution = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(_editor.Target, _editor.Parent, source.Method);
        if (resolution?.Method == null)
            throw new InvalidOperationException($"Association source '{source.Method}' was not found for {_editor.Property.Name}.");
        var items = (resolution.Method.Invoke(resolution.InvocationTarget, null) as IEnumerable)?.Cast<object>().ToList() ?? [];
        var selection = new GenericSelectionHandler<object>(items, item => item.ToString() ?? string.Empty);
        var selected = await FlowBloxServiceLocator.Instance.GetService<IGenericSelectionDialogService>()
            .ShowAsync(PropertyAssociationTexts.Get("SelectionDialog_Title"), PropertyAssociationTexts.Get("SelectionDialog_Message"), selection);
        if (selected?.Value == null || !_objects.CanMutate)
            return;
        var args = new AssociationBeforeLinkEventArgs(_editor.Property.Name, selected.Value);
        _editor.State.RelayAssociationBeforeLink(this, args);
        if (!args.Cancel && args.LinkedObject != null)
        {
            if (!_editor.Property.PropertyType.IsInstanceOfType(args.LinkedObject))
                throw new InvalidOperationException("AssociationBeforeLink returned an incompatible object.");
            _editor.Value.Value = args.LinkedObject;
        }
    }

    private Task UnlinkAsync()
    {
        _editor.Value.Value = null;
        return Task.CompletedTask;
    }

    private async Task EditAsync() => await _objects.EditAsync(_editor.Value.Value);

    private async Task DeleteAsync() => await _objects.DeleteAsync(_editor.Value.Value, () => _editor.Value.Value = null);
}
