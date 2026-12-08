using FlowBlox.Core.Models.QuickStarts;

namespace FlowBlox.Core.Interfaces;

/// <summary>
/// Encapsulates guidance resolution and per-user visibility without exposing providers or persistence details.
/// </summary>
public interface IQuickStartService
{
    IReadOnlyList<Type> GetTargetTypes();
    QuickStartDefinition? Get(Type targetType);
    QuickStartDefinition? Get(string targetTypeName, string targetAssemblyName);
    QuickStartDefinition? Get(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open);
    QuickStartDefinition? GetForAutomaticDisplay(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open);
    bool HasDefinitionFor(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open);
    bool UpdateMetadata(Type targetType, QuickStartMetadata metadata);
    bool UpdateMetadata(object target, QuickStartEvent quickStartEvent, QuickStartMetadata metadata);
}
