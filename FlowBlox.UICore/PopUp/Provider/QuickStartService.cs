using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.QuickStarts;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Resolves registered content, merges user metadata and evaluates automatic visibility independently of desktop presentation.
/// </summary>
public sealed class QuickStartService : IQuickStartService
{
    private readonly IReadOnlyList<IComponentPopupProvider> _providers;
    private readonly QuickStartStateStore _quickStartStateStore = new();

    public QuickStartService(IEnumerable<IComponentPopupProvider> providers)
    {
        _providers = providers.ToList();
    }

    public IReadOnlyList<Type> GetTargetTypes()
    {
        return _providers
            .Where(provider => provider.IsQuickStart)
            .Select(provider => provider.TargetType)
            .Distinct()
            .ToList();
    }

    public QuickStartDefinition Get(Type targetType)
    {
        ArgumentNullException.ThrowIfNull(targetType);
        var provider = FindProvider(targetType, QuickStartEvent.Open, quickStartsOnly: true);
        return GetDefinition(provider);
    }

    public QuickStartDefinition Get(string targetTypeName, string targetAssemblyName)
    {
        // Runner metadata only matches already registered types; never load assemblies or instantiate targets.
        var provider = _providers.FirstOrDefault(candidate =>
            candidate.IsQuickStart &&
            candidate.TargetType.FullName == targetTypeName &&
            candidate.TargetType.Assembly.GetName().Name == targetAssemblyName);
        return GetDefinition(provider);
    }

    public bool UpdateMetadata(Type targetType, QuickStartMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(targetType);
        ArgumentNullException.ThrowIfNull(metadata);
        var provider = FindProvider(targetType, QuickStartEvent.Open, quickStartsOnly: true);
        if (provider == null)
            return false;

        UpdateMetadata(provider, metadata);
        return true;
    }

    public QuickStartDefinition Get(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open)
    {
        var provider = FindProvider(target, quickStartEvent);
        return provider == null 
            ? null 
            : WithMetadata(provider.CreateDefinition(target), GetMetadata(provider));
    }

    public QuickStartDefinition GetForAutomaticDisplay(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open)
    {
        var provider = FindProvider(target, quickStartEvent);
        if (provider == null)
            return null;

        var metadata = GetMetadata(provider);
        if (provider.DisplayMode == QuickStartDisplayMode.OnDemand || !metadata.Visible)
            return null;

        return WithMetadata(provider.CreateDefinition(target), metadata);
    }

    public bool HasDefinitionFor(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open)
    {
        return FindProvider(target, quickStartEvent) != null;
    }

    public bool UpdateMetadata(object target, QuickStartEvent quickStartEvent, QuickStartMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var provider = FindProvider(target, quickStartEvent);
        if (provider == null)
            return false;

        UpdateMetadata(provider, metadata);
        return true;
    }

    private IComponentPopupProvider FindProvider(object target, QuickStartEvent quickStartEvent)
    {
        return target == null 
            ? null 
            : FindProvider(target.GetType(), quickStartEvent, target: target);
    }

    private QuickStartDefinition GetDefinition(IComponentPopupProvider provider)
    {
        return provider == null 
            ? null 
            : WithMetadata(provider.CreateQuickStart(), GetMetadata(provider));
    }

    private QuickStartMetadata GetMetadata(IComponentPopupProvider provider)
    {
        return new QuickStartMetadata { Visible = !_quickStartStateStore.IsCompleted(provider.OptionKey) };
    }

    private void UpdateMetadata(IComponentPopupProvider provider, QuickStartMetadata metadata)
    {
        _quickStartStateStore.SetCompleted(provider.OptionKey, !metadata.Visible);
    }

    private static QuickStartDefinition WithMetadata(QuickStartDefinition definition, QuickStartMetadata metadata)
    {
        return definition == null ? null : new QuickStartDefinition(
            definition.TargetType,
            definition.Title,
            definition.Steps,
            definition.DisplayMode,
            definition.DisplayName,
            metadata);
    }

    private IComponentPopupProvider FindProvider(
        Type targetType,
        QuickStartEvent popupEvent,
        bool quickStartsOnly = false,
        object target = null)
    {
        return _providers
            .Where(provider => provider.PopupEvent == popupEvent && provider.TargetType.IsAssignableFrom(targetType))
            .Where(provider => !quickStartsOnly || provider.IsQuickStart)
            .Where(provider => target == null || provider.CanShowFor(target, popupEvent))
            .OrderByDescending(provider => GetInheritanceDistance(targetType, provider.TargetType))
            .FirstOrDefault();
    }

    private static int GetInheritanceDistance(Type targetType, Type providerTargetType)
    {
        var distance = 0;
        for (var current = targetType; current != null; current = current.BaseType)
        {
            if (current == providerTargetType)
                return int.MaxValue - distance;
            distance++;
        }
        return providerTargetType.IsAssignableFrom(targetType) ? 0 : int.MinValue;
    }
}
