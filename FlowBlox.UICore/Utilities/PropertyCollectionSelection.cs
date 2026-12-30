using System.Collections;
using System.Reflection;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Provider.Registry;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Maps an original preselected row to its identity in the active working-copy collection.
/// </summary>
public static class PropertyCollectionSelection
{
    public static object Resolve(IList currentList, object target, PropertyInfo property, object preselectedInstance, FlowBloxRegistry registry)
    {
        if (preselectedInstance == null || currentList == null || currentList.Count == 0)
            return null;
        if (target is not FlowBloxComponent component)
            return currentList.Contains(preselectedInstance) ? preselectedInstance : null;
        var originalTarget = registry.GetOriginalRef(component) as FlowBloxComponent;
        var originalList = originalTarget != null ? property.GetValue(originalTarget) as IList : null;
        var originalIndex = originalList?.IndexOf(preselectedInstance) ?? -1;
        if (originalIndex >= 0 && originalIndex < currentList.Count)
            return currentList[originalIndex];
        return currentList.Contains(preselectedInstance) ? preselectedInstance : null;
    }
}
