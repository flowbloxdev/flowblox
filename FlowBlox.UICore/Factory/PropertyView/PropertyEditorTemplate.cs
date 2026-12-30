using Avalonia.Controls;
using Avalonia.Controls.Templates;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Creates native controls for property descriptors through Avalonia's template pipeline.
/// </summary>
public sealed class PropertyEditorTemplate : IDataTemplate
{
    public bool Match(object? data) => data is PropertyEditorDescriptor;

    public Control? Build(object? data) => data is PropertyEditorDescriptor editor ? new PropertyEditorHost(editor) : null;
}
