using System.ComponentModel;
using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Shared.PropertyView;
using FlowBlox.UICore.ViewModels.PropertyView;

namespace FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

/// <summary>
/// Describes an annotated property without storing a visual tree in the ViewModel.
/// </summary>
public sealed class PropertyEditorDescriptor : IDisposable
{
    private readonly List<PropertyEditorDescriptor> _children = [];
    private readonly List<IDisposable> _lifetimes = [];
    private PropertyCollectionEditorModel? _collection;
    public PropertyEditorDescriptor(
        PropertyInfo property,
        object target,
        object? parent,
        bool readOnly,
        PropertyControlViewModel state,
        Action<Action> dispatch)
    {
        Property = property;
        Target = target;
        Parent = parent;
        State = state;
        Value = new PropertyEditorValue(property, target, readOnly, dispatch);
        Value.Committed += OnCommitted;
        Value.PropertyChanged += ValueChanged;
    }

    public PropertyInfo Property { get; }
    public object Target { get; }
    public object? Parent { get; }
    public PropertyControlViewModel State { get; }
    public PropertyEditorValue Value { get; }
    public FlowBloxUIAttribute UI => Property.GetFlowBloxUIAttribute();
    public UIFactory Factory => Property.GetFlowBloxUIFactory();
    public bool IsReadOnly => Value.IsReadOnly;
    public bool IsDisposed { get; private set; }
    public bool IsBusy { get; private set; }
    public event EventHandler? OperationStateChanged;
    public event EventHandler? Changed;
    public event EventHandler? ValidationChanged;
    public bool HasErrors => Value.HasErrors || _children.Any(child => child.HasErrors);
    public IReadOnlyList<PropertyEditorDescriptor> Children => _children;
    public object? PreselectedInstance { get; set; }

    public PropertyCollectionEditorModel Collection
    {
        get
        {
            if (_collection != null)
                return _collection;
            _collection = new PropertyCollectionEditorModel(this);
            Own(_collection);
            return _collection;
        }
    }

    public void Own(IDisposable lifetime) => _lifetimes.Add(lifetime);

    public void AddChild(PropertyEditorDescriptor child)
    {
        _children.Add(child);
        child.Changed += ChildChanged;
        child.ValidationChanged += ChildValidationChanged;
        ValidationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RemoveChild(PropertyEditorDescriptor child)
    {
        child.Changed -= ChildChanged;
        child.ValidationChanged -= ChildValidationChanged;
        _children.Remove(child);
        child.Dispose();
        if (!IsDisposed)
            ValidationChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ChildChanged(object? sender, EventArgs args) => ReportChange();
    private void ChildValidationChanged(object? sender, EventArgs args) => ValidationChanged?.Invoke(this, EventArgs.Empty);
    private void ValueChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(Value.HasErrors))
            ValidationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ReportChange()
    {
        if (IsDisposed)
            return;
        State.HasChanges = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool TryBeginOperation()
    {
        if (IsDisposed || IsBusy)
            return false;
        IsBusy = true;
        OperationStateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void EndOperation()
    {
        IsBusy = false;
        OperationStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnCommitted(object? sender, EventArgs args) => ReportChange();

    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        foreach (var lifetime in _lifetimes)
            lifetime.Dispose();
        _lifetimes.Clear();
        foreach (var child in _children.ToArray())
            RemoveChild(child);
        Value.Dispose();
        OperationStateChanged = null;
        Changed = null;
        ValidationChanged = null;
    }
}
