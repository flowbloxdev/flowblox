using System.Reflection;

namespace FlowBlox.UICore.Shared.Interfaces;

/// <summary>
/// Keeps temporary editor-dialog adapters in the host while native property controls stay portable.
/// </summary>
public interface IPropertyEditorDialogs
{
    Task<bool> SelectFieldAsync(object target, PropertyInfo property, object parent, IPropertyTextEditor textEditor);
    Task<bool> SelectToolboxAsync(string category, IPropertyTextEditor textEditor);
}
