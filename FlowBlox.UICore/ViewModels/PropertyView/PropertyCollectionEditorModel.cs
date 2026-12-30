using System.Collections;
using System.Collections.Specialized;
using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Provider;
using FlowBlox.UICore.Events;
using FlowBlox.UICore.PropertyView.Resolver;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Utilities;
using NativeResolver = FlowBlox.UICore.Avalonia.Resolver.PropertyControlResolver;

namespace FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

/// <summary>
/// Owns collection identity, row drafts and object operations independently of virtualized cells.
/// List and grid presentation share this model and the original registry factory algorithms.
/// </summary>
public sealed class PropertyCollectionEditorModel : IDisposable
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly PropertyObjectOperations _objects;
    private readonly Dictionary<object, PropertyCollectionRow> _rows = new(ReferenceEqualityComparer.Instance);
    private IList _items;
    private INotifyCollectionChanged? _observed;
    private bool _disposed;
    private bool _moving;

    public PropertyCollectionEditorModel(PropertyEditorDescriptor editor)
    {
        _editor = editor;
        _objects = new PropertyObjectOperations(editor);
        _items = editor.Property.GetValue(editor.Target) as IList
            ?? (IList)(Activator.CreateInstance(editor.Property.PropertyType)
                ?? throw new InvalidOperationException("The collection cannot be initialized."));
        ItemType = editor.Property.PropertyType.GetGenericArguments().Single();
        SelectedItem = Shared.Utilities.PropertyCollectionSelection.Resolve(_items, editor.Target, editor.Property, editor.PreselectedInstance,
            FlowBloxRegistryProvider.GetRegistry());
        SelectedItems = SelectedItem == null ? [] : new[] { SelectedItem };
        _editor.Value.ModelRefreshed += ModelChanged;
        Observe();
    }

    public IList Items => _items;
    public Type ItemType { get; }
    public bool CanMutate => !_disposed && _objects.CanMutate;
    public bool IsReadOnly => _editor.IsReadOnly;
    public object? SelectedItem { get; set; }
    public IReadOnlyList<object> SelectedItems { get; set; } = [];
    public event EventHandler? ItemsChanged;

    public PropertyEditorDescriptor GetCellEditor(object item, PropertyInfo property)
    {
        if (!_rows.TryGetValue(item, out var row))
        {
            row = new PropertyCollectionRow(_editor, item);
            _rows.Add(item, row);
        }
        return row.GetEditor(property);
    }

    public async Task CreateAsync(bool editFirst)
    {
        var instance = await _objects.CreateAsync(ItemType, editFirst);
        if (instance == null || !CanMutate)
            return;
        _items.Add(instance);
        SelectedItem = instance;
        SelectedItems = new[] { instance };
        Publish();
    }

    public async Task EditAsync()
    {
        if (SelectedItem != null && await _objects.EditAsync(SelectedItem))
            Refresh();
    }

    public async Task DeleteAsync()
    {
        var removed = false;
        foreach (var item in SelectedItems.ToArray())
        {
            if (_items.Contains(item))
                removed |= await _objects.DeleteAsync(item, () => _items.Remove(item));
        }
        if (removed)
            Publish();
    }

    public Task MoveAsync(int direction)
    {
        var index = SelectedItem == null ? -1 : _items.IndexOf(SelectedItem);
        if (CanMutate && index >= 0 && index + direction >= 0 && index + direction < _items.Count)
        {
            var item = _items[index];
            _moving = true;
            try
            {
                _items.RemoveAt(index);
                _items.Insert(index + direction, item);
            }
            finally
            {
                _moving = false;
            }
            SelectedItem = item;
            Publish();
        }
        return Task.CompletedTask;
    }

    public Task UnlinkAsync()
    {
        if (CanMutate && !FlowBloxRegistryProvider.IsCurrentlyDetached && SelectedItem != null)
        {
            _items.Remove(SelectedItem);
            Publish();
        }
        return Task.CompletedTask;
    }

    public async Task LinkAsync()
    {
        if (!CanMutate || FlowBloxRegistryProvider.IsCurrentlyDetached)
            return;
        var source = _editor.Property.GetFlowBloxItemsSourceAttribute();
        var resolution = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(_editor.Target, _editor.Parent, source.Method);
        if (resolution?.Method == null)
            throw new InvalidOperationException($"Collection source '{source.Method}' was not found for {_editor.Property.Name}.");
        var values = (resolution.Method.Invoke(resolution.InvocationTarget, null) as IEnumerable)?.Cast<object>() ?? [];
        var selected = await FlowBloxServiceLocator.Instance.GetService<IGenericSelectionDialogService>()
            .ShowAsync(PropertyAssociationTexts.Get("SelectionDialog_Title"), PropertyAssociationTexts.Get("SelectionDialog_Message"),
                new GenericSelectionHandler<object>(values, item => item.ToString() ?? string.Empty));
        if (selected?.Value == null || !CanMutate)
            return;
        var args = new AssociationBeforeLinkEventArgs(_editor.Property.Name, selected.Value);
        _editor.State.RelayAssociationBeforeLink(this, args);
        if (args.Cancel || args.LinkedObject == null)
            return;
        if (!ItemType.IsInstanceOfType(args.LinkedObject))
            throw new InvalidOperationException("AssociationBeforeLink returned an incompatible collection item.");
        _items.Add(args.LinkedObject);
        SelectedItem = args.LinkedObject;
        SelectedItems = new[] { args.LinkedObject };
        Publish();
    }

    public void Publish()
    {
        if (_disposed || !CanMutate)
            return;
        if (_editor.Property.GetValue(_editor.Target) == null)
            _editor.Property.SetValue(_editor.Target, _items);
        _objects.Touch();
        Refresh();
    }

    private void Observe()
    {
        if (_observed != null)
            _observed.CollectionChanged -= CollectionChanged;
        _observed = _items as INotifyCollectionChanged;
        if (_observed != null)
            _observed.CollectionChanged += CollectionChanged;
    }

    private void ModelChanged(object? sender, EventArgs args)
    {
        if (_editor.Property.GetValue(_editor.Target) is IList items && !ReferenceEquals(items, _items))
        {
            _items = items;
            Observe();
        }
        Refresh();
    }

    private void CollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (!_moving)
            NativeResolver.Dispatch(Refresh);
    }

    public void Refresh()
    {
        if (_disposed)
            return;
        var current = _items.Cast<object>().ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var removed in _rows.Keys.Where(item => !current.Contains(item)).ToArray())
        {
            _rows[removed].Dispose();
            _rows.Remove(removed);
        }
        if (SelectedItem != null && !current.Contains(SelectedItem))
            SelectedItem = null;
        SelectedItems = SelectedItems.Where(current.Contains).ToArray();
        ItemsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _editor.Value.ModelRefreshed -= ModelChanged;
        if (_observed != null)
            _observed.CollectionChanged -= CollectionChanged;
        foreach (var row in _rows.Values)
            row.Dispose();
        _rows.Clear();
        ItemsChanged = null;
    }
}
