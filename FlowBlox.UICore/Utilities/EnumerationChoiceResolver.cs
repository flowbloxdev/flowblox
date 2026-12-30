using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.UICore.Shared.Models;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Resolves enum labels, nullable entries and group icons once for both UI implementations.
/// </summary>
public static class EnumerationChoiceResolver
{
    public static IReadOnlyList<EnumerationChoice> Resolve(Type enumType, bool nullable)
    {
        var choices = Enum.GetValues(enumType).Cast<Enum>()
            .Select(value =>
            {
                var group = enumType.GetField(value.ToString())?.GetCustomAttribute<FlowBloxEnumerationGroupAttribute>();
                return new EnumerationChoice(value.GetDisplayName(), value, group?.GetDisplayName(), group?.IconDefinition ?? default);
            })
            .ToList();
        if (nullable)
            choices.Insert(0, new EnumerationChoice(string.Empty, null, null, default));
        return choices;
    }
}
