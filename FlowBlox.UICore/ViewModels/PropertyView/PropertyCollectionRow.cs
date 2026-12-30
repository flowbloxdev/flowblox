using System.Reflection;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Resolver;
using NativeResolver = FlowBlox.UICore.Avalonia.Resolver.PropertyControlResolver;

namespace FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

/// <summary>
/// Owns row editor drafts beyond cell virtualization and releases them when the row is removed.
/// </summary>
public sealed class PropertyCollectionRow : IDisposable
{
    private readonly PropertyEditorDescriptor _owner;
    private readonly object _item;
    private readonly NativeResolver _resolver;
    private readonly PropertyControlBindingContext _context;
    private readonly Dictionary<PropertyInfo, PropertyEditorDescriptor> _editors = [];

    public PropertyCollectionRow(PropertyEditorDescriptor owner, object item)
    {
        _owner = owner;
        _item = item;
        _resolver = new NativeResolver(owner.Target);
        _context = new PropertyControlBindingContext(item, trackModelChanges: false, dispatch: NativeResolver.Dispatch);
    }

    public PropertyEditorDescriptor GetEditor(PropertyInfo property)
    {
        if (_editors.TryGetValue(property, out var existing))
            return existing;
        var state = _resolver.Resolve(property, _item, _owner.IsReadOnly, null!, _context);
        state.AllowHasChangesUpdate = true;
        var editor = (PropertyEditorDescriptor)state.Control;
        editor.Value.ReadOnlyGuard = () => _owner.IsDisposed || _owner.IsReadOnly;
        _editors.Add(property, editor);
        _owner.AddChild(editor);
        return editor;
    }

    public void Dispose()
    {
        _context.Dispose();
        foreach (var editor in _editors.Values)
            _owner.RemoveChild(editor);
        _editors.Clear();
        _resolver.Dispose();
    }
}
