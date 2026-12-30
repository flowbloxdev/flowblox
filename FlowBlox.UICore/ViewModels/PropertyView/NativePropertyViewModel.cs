using System.ComponentModel;
using FlowBlox.UICore.Shared.PropertyView;
using FlowBlox.UICore.ViewModels.PropertyView;
using NativeResolver = FlowBlox.UICore.Avalonia.Resolver.PropertyControlResolver;

namespace FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

/// <summary>
/// Supplies native descriptors and draft validation to the original shared property model.
/// </summary>
public sealed class PropertyViewModel : PropertyViewModelBase
{
    public PropertyViewModel() : base(
        parent => new NativeResolver(parent),
        trackModelChanges: false,
        dispatch: NativeResolver.Dispatch)
    {
    }

    public IReadOnlyList<PropertyEditorDescriptor> Editors =>
        (ControlResolver as NativeResolver)?.Editors ?? Array.Empty<PropertyEditorDescriptor>();

    public bool HasErrors => Editors.Any(editor => editor.HasErrors);

    public void Open(
        object target,
        bool readOnly = false,
        object? parent = null,
        string? preselectedProperty = null,
        bool deepCopy = true,
        bool detached = false,
        bool nestedTransaction = false) =>
        base.Open(target, parent, deepCopy, readOnly, preselectedProperty, detached: detached, nestedTransaction: nestedTransaction);

    protected override void OnSchemaResolved()
    {
        foreach (var editor in Editors)
        {
            editor.ValidationChanged += ValidationChanged;
            editor.Changed += ValueCommitted;
        }
        OnPropertyChanged(nameof(HasErrors));
    }

    protected override void OnSchemaReleasing()
    {
        foreach (var editor in Editors)
        {
            editor.ValidationChanged -= ValidationChanged;
            editor.Changed -= ValueCommitted;
        }
    }

    protected override IEnumerable<string> GetEditorValidationMessages() =>
        GetAllEditors(Editors).Where(editor => editor.Value.HasErrors)
            .SelectMany(editor => editor.Value.GetErrors(null).Cast<string>());

    private static IEnumerable<PropertyEditorDescriptor> GetAllEditors(IEnumerable<PropertyEditorDescriptor> editors)
    {
        foreach (var editor in editors)
        {
            yield return editor;
            foreach (var child in GetAllEditors(editor.Children))
                yield return child;
        }
    }

    private void ValueCommitted(object? sender, EventArgs args) => IsDirty = true;

    private void ValidationChanged(object? sender, EventArgs args) => OnPropertyChanged(nameof(HasErrors));
}
