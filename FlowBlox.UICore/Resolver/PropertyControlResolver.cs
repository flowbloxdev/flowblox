using System.Reflection;
using Avalonia.Threading;
using FlowBlox.Core.Attributes;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Resolver;
using FlowBlox.UICore.ViewModels.PropertyView;

namespace FlowBlox.UICore.Avalonia.Resolver;

/// <summary>
/// Supplies native editor descriptors while sharing the original annotation resolver.
/// </summary>
public sealed class PropertyControlResolver(object? parent = null) : PropertyControlResolverBase, IDisposable
{
    private readonly List<PropertyEditorDescriptor> _editors = [];

    public IReadOnlyList<PropertyEditorDescriptor> Editors => _editors;

    protected override object CreateEditor(
        PropertyInfo property,
        object target,
        string displayName,
        FlowBloxUIAttribute uiAttribute,
        bool readOnly,
        object preselectedInstance,
        PropertyControlViewModel propertyControlViewModel)
    {
        var editor = new PropertyEditorDescriptor(property, target, parent, readOnly, propertyControlViewModel, Dispatch);
        editor.PreselectedInstance = preselectedInstance;
        _editors.Add(editor);
        return editor;
    }

    internal static void Dispatch(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Post(action);
    }

    public void Dispose()
    {
        foreach (var editor in _editors)
            editor.Dispose();
        _editors.Clear();
    }
}
